using System;
using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using System.Text;
namespace SmLab {
internal sealed class Frame {
    public string Stage="Lista para probar", Detail="Pulsa Iniciar prueba para contrastar los cálculos de la GPU con una referencia de CPU.", FileNote="Los informes se guardan en la carpeta Resultados, junto al programa.";
    public int Declared, Confirmed, Errors, Rounds, Total=12;
    public string Hardware="Buscando dispositivos en CUDA…";
    public bool Running, Finished, Complete;
    public readonly List<uint> Ids=new List<uint>();
    public readonly List<int> Marks=new List<int>();
    public Frame(){}
    public Frame(Report r,string msg,bool done,string saved) {
        Hardware=r.Card.Details; Total=r.Passes; Declared=r.Declared; Confirmed=r.Verified; Errors=r.Errors; Rounds=r.Completed;
        Running=!done; Finished=done; Complete=done && r.Complete;
        Stage=done?r.Conclusion:"Prueba en curso";
        Detail=done?r.Explain():msg;
        if(saved!="") FileNote=saved;
        foreach(Row row in r.Rows.Values) {
            Ids.Add(row.Id);
            Marks.Add(row.Bad>0?-1:row.Verified?1:0);
        }
    }
}
internal static class ScreenArt {
    public const int W=900,H=644;
    public static Color Hex(string v){return ColorTranslator.FromHtml("#"+v);}
    public static readonly Color BG=Hex("0C121A"), Panel=Hex("151F2B"), Line=Hex("293745"), White=Hex("F3F7FC"),
        Muted=Hex("A8BACB"), Aqua=Hex("56E9C0"), Gold=Hex("FFC46D"), Red=Hex("FF8F80"), Blue=Hex("7EC5FF");
    public static Font FontOf(float size, bool bold) {return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
    internal static void Label(Graphics g,string value,int x,int y,int w,int h,float size,Color c,bool bold=false,int align=0) {
        using(var f=FontOf(size,bold)) using(var b=new SolidBrush(c)) using(var a=new StringFormat()) {
            a.Alignment=align==1?StringAlignment.Center:align==2?StringAlignment.Far:StringAlignment.Near;
            a.LineAlignment=StringAlignment.Center; a.Trimming=StringTrimming.EllipsisCharacter;
            a.FormatFlags=StringFormatFlags.NoWrap;
            g.DrawString(value,f,b,new RectangleF(x,y,w,h),a);
        }
    }
    internal static void Box(Graphics g,Color c,int x,int y,int w,int h,int radius=8) {
        int d=2*radius;
        using(var b=new SolidBrush(c)) using(var p=new GraphicsPath()) {
            if(w<=d || h<=d) {g.FillRectangle(b,x,y,w,h);return;}
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();g.FillPath(b,p);
        }
    }
    static void Card(Graphics g, int x,string title,string value,string unit,Color c) {
        Box(g,Panel,x,126,272,95,11);
        Label(g,title,x+16,137,245,21,14,Muted,true);
        Label(g,value,x+14,155,242,58,35,c,true);
        Label(g,unit,x+104,176,150,26,13,Muted,false,2);
    }
    static void Legend(Graphics g,int x,Color c,string word) {
        Box(g,c,x,254,9,9,4);Label(g,word,x+14,245,95,25,12,Muted);
    }
    public static void Draw(Graphics g,Frame f,int page) {
        g.Clear(BG);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var b=new SolidBrush(Aqua)) for(int i=0;i<3;i++) {
            int x=30+i*10;
            g.FillPolygon(b,new[]{new Point(x,33),new Point(x+7,17),new Point(x+14,17),new Point(x+7,33)});
        }
        Label(g,"TUKARAM    /    ÉPICA DIGITAL",72,12,360,26,13,White,true);
        Label(g,"CUDA   /   SM  3.0",323,12,192,26,13,Muted,true,0);
        Box(g,Line,32,49,836,1);
        Label(g,f.Hardware,30,94,840,24,14,Muted);
        Color state=f.Running?Blue:!f.Finished?Muted:f.Complete?Aqua:f.Errors>0?Red:Gold;
        Box(g,Panel,627,7,241,35,16);
        Box(g,state,642,19,10,10,4);
        Label(g,f.Stage,659,7,200,35,14,state,true,1);
        bool read=f.Declared>0, has=f.Rounds>0;
        Card(g,32,"SM declarados por CUDA",read?f.Declared.ToString():"—","según el driver",White);
        Card(g,314,"SM verificados",has?f.Confirmed.ToString():"—","con cálculo válido",Aqua);
        Card(g,596,"Hilos con errores",has?f.Errors.ToString():"—",f.Errors>999?"":"GPU frente a CPU",f.Errors>0?Red:White);
        Label(g,"Identificadores de SM observados",30,239,390,34,18,White,true);
        Legend(g,482,Aqua,"Verificado"); Legend(g,586,Gold,"Parcial"); Legend(g,669,Red,"Error");Legend(g,741,Hex("455568"),"Sin muestra");
        for(int i=0;i<80;i++) {
            int x=32+(i%16)*52+(i%16)/2, y=280+(i/16)*37;
            int slot=page*80+i;
            if(slot>=Math.Max(f.Declared,f.Ids.Count)) continue;
            bool exists=slot<f.Ids.Count;
            int k=exists?f.Marks[slot]:0;
            Color tile=!exists?Panel:k==1?Hex("103D37"):k==0?Hex("473626"):Hex("512828");
            Color ink=!exists?Hex("63778B"):k==1?Aqua:k==0?Gold:Red;
            Box(g,tile,x,y,45,31,5);
            Label(g,exists?f.Ids[slot].ToString():"·",x,y,45,31,exists?(f.Ids[slot]>999?11:14):20,ink,true,1);
        }
        Label(g,"Cada casilla numerada representa un ID distinto. Puede haber saltos en la numeración.",30,460,700,25,13,Muted);
        Label(g,f.Rounds+" / "+f.Total+" rondas",714,460,153,25,13,White,true,2);
        Box(g,Line,32,493,836,5,2);
        if(f.Rounds>0)Box(g,f.Errors>0?Red:Aqua,32,493,836*f.Rounds/f.Total,5,2);
        Label(g,f.Detail,30,508,840,28,15,White,true);
        Label(g,f.FileNote,30,538,840,20,13,Muted);
        Box(g,Line,32,571,836,1);
        int pages=Math.Max(1,(Math.Max(f.Declared,f.Ids.Count)+79)/80);
        if(pages>1) Label(g,"Página "+(page+1)+" de "+pages,80,586,145,40,14,White,true,1);
        else Label(g,"INT32    +    FP32",31,586,287,40,14,Muted,true);
    }
}
internal sealed class Choice : Button {
    public readonly List<object> Items=new List<object>();
    int index=-1;
    public event EventHandler SelectedIndexChanged;
    public int SelectedIndex {
        get{return index;}
        set {
            if(value< -1 || value>=Items.Count) return;
            index=value;
            Text=index<0?"":Items[index].ToString();
            Invalidate();
            if(SelectedIndexChanged!=null) SelectedIndexChanged(this,EventArgs.Empty);
        }
    }
    public object SelectedItem {
        get{return index>=0&&index<Items.Count?Items[index]:null;}
        set{SelectedIndex=Items.IndexOf(value);}
    }
    public Choice() {
        FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;
        Font=ScreenArt.FontOf(14,true);Cursor=Cursors.Hand;
        DoubleBuffered=true;UseMnemonic=false;
    }
    protected override void OnPaint(PaintEventArgs e) {
        var g=e.Graphics;
        g.Clear(Focused&&Enabled?ScreenArt.Line:ScreenArt.Panel);
        var r=new Rectangle(11,0,Width-38,Height);
        TextRenderer.DrawText(g,Text,Font,r,Enabled?ScreenArt.White:ScreenArt.Muted,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine);
        using(var line=new Pen(Enabled?ScreenArt.Aqua:ScreenArt.Muted,1.8f)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            int x=Width-18,y=Height/2-2;
            g.DrawLines(line,new Point[]{new Point(x-4,y),new Point(x,y+4),new Point(x+4,y)});
        }
    }
    protected override void OnClick(EventArgs e) {
        base.OnClick(e);
        if(Items.Count==0 || !Enabled)return;
        ContextMenuStrip menu=new ContextMenuStrip{Font=Font};
        for(int i=0;i<Items.Count;i++){
            int n=i;
            var opt=new ToolStripMenuItem(Items[n].ToString().Replace("&","&&"));
            opt.Checked=(n==index);
            opt.Click+=delegate {SelectedIndex=n;};
            menu.Items.Add(opt);
        }
        menu.MinimumSize=new Size(Width,0);
        menu.Closed+=delegate {if(IsHandleCreated&&!IsDisposed) BeginInvoke((Action)delegate{menu.Dispose();});};
        menu.Show(this,new Point(0,Height));
    }
}
internal sealed class MainScreen: Form {
    Frame picture=new Frame();
    Button run,view,copy,back,next,tensor;
    Choice choose,mode;
    int page=0;
    string last="",discoveryNote="";
    bool active=false, detecting=false;
    volatile bool stop=false;
    List<Adapter> adapters=new List<Adapter>();
    Dictionary<int,Frame> pictures=new Dictionary<int,Frame>();
    Dictionary<int,string> reports=new Dictionary<int,string>();
    public MainScreen() {
        Text="Tukaram  /  CUDA SM 3.0    /    SM y Tensor Cores"; BackColor=ScreenArt.BG;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(ScreenArt.W,ScreenArt.H);
        DoubleBuffered=true; ShowIcon=false;
        choose=Picker(32,560);mode=Picker(603,265);
        choose.Text="Seleccionar GPU";choose.AccessibleName="GPU";mode.AccessibleName="Rondas y selección de GPU";
        mode.Items.Add("GPU elegida   ·   12 rondas");
        mode.Items.Add("GPU elegida   ·   120 rondas");
        mode.SelectedIndex=0;
        tensor=MakeButton("Tensor Cores  ›",461,151,true);
        tensor.Bounds=new Rectangle(461,8,151,34);
        tensor.Click+=delegate {
            if(active||detecting||choose.SelectedIndex<0) return;
            using(var w=new TensorWindow(adapters[choose.SelectedIndex])) w.ShowDialog(this);
        };
        run=MakeButton("Iniciar prueba",678,190,true);
        view=MakeButton("Ver informe",514,152,false);
        copy=MakeButton("Copiar informe",336,166,false);
        back=MakeButton("‹",32,44,false);
        next=MakeButton("›",229,44,false);
        back.Visible=next.Visible=false;
        tensor.Enabled=choose.Enabled=mode.Enabled=run.Enabled=view.Enabled=copy.Enabled=false;
        run.Click+=delegate { if(active){stop=true;run.Text="Deteniendo…";run.Enabled=false;}
                              else if(adapters.Count==0) Scan();else Start();};
        back.Click+=delegate{page--;Paging();};next.Click+=delegate{page++;Paging();};
        choose.SelectedIndexChanged+=delegate{if(!active&&!detecting) ShowCurrent();};
        mode.SelectedIndexChanged+=delegate{if(!active&&!detecting) ShowCurrent();};
        view.Click+=delegate {OpenReport();};
        copy.Click+=delegate { try {Clipboard.SetText(last);copy.Text="Copiado";} catch(Exception e) {MessageBox.Show(this,e.Message,Text);} };
        Shown+=delegate {Scan();};
    }
    Choice Picker(int x,int w) {
        var b=new Choice{Bounds=new Rectangle(x,60,w,32)};
        Controls.Add(b);
        return b;
    }
    Button MakeButton(string t,int x,int w,bool high) {
        Button b=new Button();
        b.Bounds=new Rectangle(x,585,w,43); b.Text=t;b.UseVisualStyleBackColor=false;
        b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderSize=0;
        b.Font=ScreenArt.FontOf(15,true);b.ForeColor=high?ScreenArt.BG:ScreenArt.White;
        b.BackColor=high?ScreenArt.Aqua:ScreenArt.Line; b.Cursor=Cursors.Hand;
        b.FlatAppearance.MouseOverBackColor=high?ScreenArt.Hex("8EF9D6"):ScreenArt.Hex("3C5066");
        Controls.Add(b);
        return b;
    }
    void OpenReport() {
        using(Form dialog=new Form()) using(TextBox box=new TextBox()) {
            dialog.Text="Informe CUDA    /    SM 3.0";
            dialog.StartPosition=FormStartPosition.CenterParent;
            dialog.ClientSize=new Size(795,530);dialog.ShowIcon=false;
            box.Font=new Font("Consolas",14,FontStyle.Regular,GraphicsUnit.Pixel);
            box.Multiline=true;box.ReadOnly=true;box.WordWrap=false;
            box.ScrollBars=ScrollBars.Both; box.BackColor=ScreenArt.Panel;
            box.ForeColor=ScreenArt.White; box.BorderStyle=BorderStyle.None;
            box.Text=last;box.Dock=DockStyle.Fill;box.Select(0,0);
            dialog.Controls.Add(box);dialog.ShowDialog(this);
        }
    }
    protected override void OnPaint(PaintEventArgs e) {base.OnPaint(e);ScreenArt.Draw(e.Graphics,picture,page);}
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if(active && e.CloseReason==CloseReason.UserClosing) {stop=true;e.Cancel=true;return;}
        base.OnFormClosing(e);
    }
    void Post(Action a) {
        if(IsDisposed||!IsHandleCreated) return;
        try {BeginInvoke(a);} catch(InvalidOperationException) {}
    }
    void Paging() {
        int pages=Math.Max(1,(Math.Max(picture.Declared,picture.Ids.Count)+79)/80);
        page=Math.Max(0,Math.Min(page,pages-1));
        back.Visible=next.Visible=pages>1;back.Enabled=page>0;next.Enabled=page<pages-1;
        Invalidate();
    }
    void Scan() {
        if(detecting||active) return;
        detecting=true;run.Enabled=false;picture=new Frame{Stage="Detectando",Detail="Consultando los dispositivos que expone el controlador NVIDIA."};
        Paging();
        ThreadPool.QueueUserWorkItem(delegate(object ignored) {
            string note="";
            var found=new List<Adapter>();
            try {found=Gpu.Discover(out note);}
            catch(DllNotFoundException){note="No se ha encontrado la biblioteca CUDA del controlador NVIDIA en Windows.";}
            catch(Exception e){note=e.Message;}
            Post(delegate {
                adapters=found;discoveryNote=note;choose.Items.Clear();
                foreach(Adapter a in adapters) choose.Items.Add(a);
                if(adapters.Count>1 && mode.Items.Count==2) {
                    mode.Items.Add("Todas en serie   ·   12 rondas");
                    mode.Items.Add("Todas en serie   ·   120 rondas");
                }
                tensor.Enabled=choose.Enabled=mode.Enabled=adapters.Count>0;
                detecting=false;run.Enabled=true;
                if(adapters.Count>0) choose.SelectedIndex=0;
                else {
                    run.Text="Volver a detectar";
                    picture=new Frame{Stage="Sin GPU disponible",Hardware="Windows x64   /   Se requiere controlador NVIDIA con CUDA",
                       Detail=note,FileNote="Si tienes una GPU compatible, comprueba el controlador en el Administrador de dispositivos."};
                    Paging();
                }
            });
        });
    }
    void ShowCurrent() {
        if(choose.SelectedIndex<0) return;
        Adapter a=adapters[choose.SelectedIndex];
        page=0;
        if(!pictures.TryGetValue(a.Index,out picture)) {
            picture=new Frame{Hardware=a.Details,Declared=a.Count,Total=mode.SelectedIndex%2==1?120:12};
            if(discoveryNote!="")picture.FileNote=discoveryNote;
        }
        run.Text=mode.SelectedIndex>=2?"Probar todas":picture.Finished?"Repetir prueba":"Iniciar prueba";
        copy.Text="Copiar informe";
        copy.Enabled=view.Enabled=reports.TryGetValue(a.Index,out last);
        Paging();
    }
    void Present(Adapter a,Frame f,string text) {
        Post(delegate {
            if(choose.SelectedItem!=a){choose.SelectedItem=a;page=0;}
            picture=f;
            if(text!=null){pictures[a.Index]=f;reports[a.Index]=text;}
            Paging();
        });
    }
    void Start() {
        if(active || detecting || choose.SelectedIndex<0) return;
        bool all=mode.SelectedIndex>=2;
        int passes=mode.SelectedIndex%2==1?120:12;
        var jobs=all?new List<Adapter>(adapters):new List<Adapter>{adapters[choose.SelectedIndex]};
        stop=false;active=true;page=0;
        tensor.Enabled=choose.Enabled=mode.Enabled=view.Enabled=copy.Enabled=false;
        run.Text="Detener";copy.Text="Copiar informe";
        ThreadPool.QueueUserWorkItem(delegate(object ignored) {
            int finished=0,passed=0;
            foreach(Adapter current in jobs) {
                if(stop) break;
                Adapter a=current;
                var r=new Report{Card=a,Declared=a.Count,Passes=passes};
                try {
                    Gpu.Run(r,delegate(string s){ Present(a,new Frame(r,s,false,""),null); },delegate{return stop;});
                } catch(Exception e) {r.Problem=e.Message;}
                string note;
                try {note=r.Save(AppDomain.CurrentDomain.BaseDirectory);}
                catch(Exception e) {note="No se pudo guardar. Usa Copiar informe. "+e.Message;}
                finished++;if(r.Complete) passed++;
                Present(a,new Frame(r,"",true,note),r.Summary());
            }
            Post(delegate {
                active=false;tensor.Enabled=choose.Enabled=mode.Enabled=run.Enabled=true;
                ShowCurrent();
                if(all) {
                    string msg="GPU con cobertura completa en esta serie   "+passed+" / "+jobs.Count+".\r\n";
                    if(finished<jobs.Count)msg+="Pruebas procesadas   "+finished+".\r\n";
                    msg+="\r\nSelecciona cada tarjeta para consultar su último informe.";
                    MessageBox.Show(this,msg,"Resultados de la serie",MessageBoxButtons.OK,MessageBoxIcon.Information);
                }
            });
        });
    }
}
internal static class Entry {
    [STAThread] public static void Main() {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainScreen());
    }
}
}

