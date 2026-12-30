using System;
using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;
using System.Text;
namespace AsusSm {
internal sealed class Frame {
    public string Stage="Lista para probar", Detail="Pulsa Iniciar prueba para contrastar los cálculos de la GPU con una referencia de CPU.", FileNote="Los informes se guardan en la carpeta Resultados, junto al programa.";
    public int Declared, Confirmed, Errors, Rounds;
    public bool Running, Finished, Complete;
    public readonly List<uint> Ids=new List<uint>();
    public readonly List<int> Marks=new List<int>();
    public Frame(){}
    public Frame(Report r,string msg,bool done,string saved) {
        Declared=r.Declared; Confirmed=r.Verified; Errors=r.Errors; Rounds=r.Completed;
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
    static void Label(Graphics g,string value,int x,int y,int w,int h,float size,Color c,bool bold=false,int align=0) {
        using(var f=FontOf(size,bold)) using(var b=new SolidBrush(c)) using(var a=new StringFormat()) {
            a.Alignment=align==1?StringAlignment.Center:align==2?StringAlignment.Far:StringAlignment.Near;
            a.LineAlignment=StringAlignment.Center; a.Trimming=StringTrimming.EllipsisCharacter;
            a.FormatFlags=StringFormatFlags.NoWrap;
            g.DrawString(value,f,b,new RectangleF(x,y,w,h),a);
        }
    }
    static void Box(Graphics g,Color c,int x,int y,int w,int h,int radius=8) {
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
        Label(g,unit,x+100,176,154,26,13,Muted,false,2);
    }
    static void Legend(Graphics g,int x,Color c,string word) {
        Box(g,c,x,254,9,9,4);Label(g,word,x+14,245,95,25,12,Muted);
    }
    public static void Draw(Graphics g,Frame f) {
        g.Clear(BG);g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        using(var b=new SolidBrush(Aqua)) for(int i=0;i<3;i++) {
            int x=30+i*10;
            g.FillPolygon(b,new[]{new Point(x,33),new Point(x+7,17),new Point(x+14,17),new Point(x+7,33)});
        }
        Label(g,"TUKARAM    /    ÉPICA DIGITAL",72,12,360,26,13,White,true);
        Label(g,"G634JY     /     AD103      •      CUDA   1.0.1",480,12,388,26,13,Muted,true,2);
        Box(g,Line,32,49,836,1);
        Label(g,"RTX 4090 Laptop",28,52,530,50,32,White,true);
        Label(g,"Verificación de multiprocesadores     /     INT32  +  FP32",31,91,570,23,14,Muted);
        Color state=f.Running?Blue:!f.Finished?Muted:f.Complete?Aqua:f.Errors>0?Red:Gold;
        Box(g,Panel,627,66,241,40,18);
        Box(g,state,642,81,10,10,4);
        Label(g,f.Stage,659,66,200,40,14,state,true,1);
        bool read=f.Declared>0, has=f.Rounds>0;
        Card(g,32,"SM declarados por CUDA",read?f.Declared.ToString():"—","de 80 posibles",White);
        Card(g,314,"SM verificados",has?f.Confirmed.ToString():"—","con cálculo válido",Aqua);
        Card(g,596,"Errores de cálculo",has?f.Errors.ToString():"—",f.Errors>999?"":"GPU frente a CPU",f.Errors>0?Red:White);
        Label(g,"Identificadores de SM observados",30,239,390,34,18,White,true);
        Legend(g,482,Aqua,"Verificado"); Legend(g,586,Gold,"Parcial"); Legend(g,669,Red,"Error");Legend(g,741,Hex("455568"),"Sin muestra");
        for(int i=0;i<80;i++) {
            int x=32+(i%16)*52+(i%16)/2, y=280+(i/16)*37;
            bool exists=i<f.Ids.Count;
            int k=exists?f.Marks[i]:0;
            Color tile=!exists?Panel:k==1?Hex("103D37"):k==0?Hex("473626"):Hex("512828");
            Color ink=!exists?Hex("63778B"):k==1?Aqua:k==0?Gold:Red;
            Box(g,tile,x,y,45,31,5);
            Label(g,exists?f.Ids[i].ToString():"·",x,y,45,31,exists?14:20,ink,true,1);
        }
        Label(g,"Los ID pueden tener huecos. Cada casilla numerada representa un ID distinto.",30,460,700,25,13,Muted);
        Label(g,f.Rounds+" / "+Report.Passes+" rondas",714,460,153,25,13,White,true,2);
        Box(g,Line,32,493,836,5,2);
        if(f.Rounds>0)Box(g,f.Errors>0?Red:Aqua,32,493,836*f.Rounds/Report.Passes,5,2);
        Label(g,f.Detail,30,508,840,28,15,White,true);
        Label(g,f.FileNote,30,538,840,20,13,Muted);
        Box(g,Line,32,571,836,1);
        Label(g,"ASUS ROG Strix SCAR 16",30,586,284,40,14,Muted,true);
    }
}
internal sealed class MainScreen: Form {
    Frame picture=new Frame();
    Button run,view,copy;
    string last="";
    bool active=false;
    public MainScreen() {
        Text="Prueba CUDA   /   ASUS G634JY"; BackColor=ScreenArt.BG;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(ScreenArt.W,ScreenArt.H);
        DoubleBuffered=true; ShowIcon=false;
        run=MakeButton("Iniciar prueba",678,190,true);
        view=MakeButton("Ver informe",514,152,false);
        copy=MakeButton("Copiar informe",336,166,false);
        view.Enabled=copy.Enabled=false;
        run.Click+=delegate {Start();};
        view.Click+=delegate {OpenReport();};
        copy.Click+=delegate { try {Clipboard.SetText(last);copy.Text="Copiado";} catch(Exception e) {MessageBox.Show(this,e.Message,Text);} };
        AcceptButton=run;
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
            dialog.Text="Informe CUDA    /    ASUS G634JY";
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
    protected override void OnPaint(PaintEventArgs e) {base.OnPaint(e);ScreenArt.Draw(e.Graphics,picture);}
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if(active && e.CloseReason==CloseReason.UserClosing) {e.Cancel=true;return;}
        base.OnFormClosing(e);
    }
    void Present(Frame next,string result) {
        if(IsDisposed||!IsHandleCreated) return;
        try {
            BeginInvoke((Action)delegate {
                picture=next;
                if(result!=null) {
                    active=false;run.Enabled=true;run.Text="Repetir prueba";
                    last=result;view.Enabled=copy.Enabled=true;
                }
                Invalidate();
            });
        } catch(InvalidOperationException) {}
    }
    void Start() {
        if(active) return;
        active=true;last="";copy.Text="Copiar informe";run.Text="Calculando…";
        run.Enabled=view.Enabled=copy.Enabled=false;
        ThreadPool.QueueUserWorkItem(delegate(object ignored) {
            Report report=new Report();
            try {
                Gpu.Run(report,delegate(string s){ Present(new Frame(report,s,false,""),null); });
            } catch(DllNotFoundException) {
                report.Problem="No se pudo acceder a nvcuda.dll del controlador NVIDIA de Windows.";
            } catch(Exception e) {report.Problem=e.Message;}
            string note="Sin guardar. Puedes consultar o copiar el informe.";
            if(report.Name!="") {
                try {
                    string path=report.Save(AppDomain.CurrentDomain.BaseDirectory);
                    note="Guardado en Resultados\\"+Path.GetFileName(path);
                } catch(Exception e) {note="No se pudo guardar. Usa Copiar informe. "+e.Message;}
            }
            Present(new Frame(report,"",true,note),report.Summary());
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

