using System;
using System.IO;
using System.Drawing;
using System.Drawing.Text;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Windows.Forms;
using Art=SmLab.ScreenArt;
namespace SmLab {
internal sealed class TensorWindow : Form {
    readonly Adapter card;
    TensorReport report;
    Button run,load,clear,view,copy;
    bool running=false,finished=false;
    volatile bool stop=false;
    string status="Selecciona Iniciar prueba para medir los formatos compatibles.";
    string file="Los informes TXT y CSV se guardan en Resultados, junto al ejecutable.";
    public TensorWindow(Adapter a) {
        card=a;report=new TensorReport(card);
        Text="Tukaram CUDA SM 3.0    /    Tensor Cores";BackColor=Art.BG;
        AutoScaleMode=AutoScaleMode.None;FormBorderStyle=FormBorderStyle.FixedSingle;
        StartPosition=FormStartPosition.CenterParent;MaximizeBox=false;ShowIcon=false;
        ClientSize=new Size(Art.W,Art.H);DoubleBuffered=true;
        load=Make("Cargar referencia",32,178,false);
        clear=Make("Quitar",218,86,false);
        view=Make("Ver informe",353,141,false);
        copy=Make("Copiar informe",502,158,false);
        run=Make("Iniciar prueba",678,190,true);
        view.Enabled=copy.Enabled=clear.Enabled=false;
        run.Click+=delegate {if(running) Stop();else Start();};
        load.Click+=delegate {LoadReference();};
        clear.Click+=delegate {SetReference(null);};
        view.Click+=delegate {ShowReport();};
        copy.Click+=delegate {
            try {Clipboard.SetText(report.Summary());copy.Text="Copiado";}
            catch(Exception e) {MessageBox.Show(this,e.Message,Text);}
        };
    }
    Button Make(string title,int x,int width,bool primary) {
        var b=new Button{Bounds=new Rectangle(x,585,width,43),Text=title,FlatStyle=FlatStyle.Flat,
            UseVisualStyleBackColor=false,Cursor=Cursors.Hand,Font=Art.FontOf(15,true),
            ForeColor=primary?Art.BG:Art.White,BackColor=primary?Art.Aqua:Art.Line};
        b.FlatAppearance.BorderSize=0;
        b.FlatAppearance.MouseOverBackColor=primary?Art.Hex("8EF9D6"):Art.Hex("3C5066");
        Controls.Add(b);return b;
    }
    static void Label(Graphics g,string s,int x,int y,int w,int h,float size,Color c,bool bold=false,int align=0) {
        Art.Label(g,s,x,y,w,h,size,c,bold,align);
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        Graphics g=e.Graphics;g.Clear(Art.BG);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        Label(g,"TUKARAM   /   ÉPICA DIGITAL",29,11,330,24,13,Art.Aqua,true);
        Label(g,"CUDA SM   /   3.0",650,11,221,24,13,Art.Muted,true,2);
        Art.Box(g,Art.Line,32,43,836,1);
        Label(g,"Tensor Cores",28,49,290,44,30,Art.White,true);
        Label(g,"MMA densa    /    Acumulación FP32    /    Mediana de 9 muestras",294,57,577,29,14,Art.Muted,false,2);
        Label(g,card.ToString(),29,94,840,25,17,Art.White,true);
        Label(g,card.Details,29,118,840,23,14,Art.Muted);
        Label(g,"FORMATO",44,153,119,24,12,Art.Muted,true);
        Label(g,"TFLOPS",164,153,172,24,12,Art.Muted,true);
        Label(g,"ACTUAL",335,153,107,24,12,Art.Aqua,true,2);
        Label(g,"REFERENCIA",452,153,110,24,12,Art.Blue,true,2);
        Label(g,"CAMBIO",569,153,110,24,12,Art.Muted,true,2);
        Label(g,"VERIFICACIÓN",690,153,164,24,12,Art.Muted,true,1);
        double ceiling=0.01;
        for(int i=0;i<4;i++) {
            if(report.Rows[i].Valid) ceiling=Math.Max(ceiling,report.Rows[i].Rate);
            if(report.HasRef(i)) ceiling=Math.Max(ceiling,report.Reference.Rows[i].Rate);
        }
        for(int i=0;i<4;i++) {
            int y=184+64*i;
            Sample s=report.Rows[i],r=report.HasRef(i)?report.Reference.Rows[i]:null;
            Art.Box(g,Art.Panel,32,y,836,57,8);
            Label(g,s.Mode.Name,44,y+2,112,30,19,Art.White,true);
            Label(g,(i==3?"E4M3  ·  ":"")+s.Mode.Shape,45,y+28,120,23,12,Art.Muted);
            Art.Box(g,Art.Line,166,y+18,158,8,3);
            Art.Box(g,Art.Line,166,y+32,158,6,2);
            if(s.Valid) Art.Box(g,Art.Aqua,166,y+18,Math.Max(1,(int)Math.Round(158*s.Rate/ceiling)),8,3);
            if(r!=null) Art.Box(g,Art.Blue,166,y+32,Math.Max(1,(int)Math.Round(158*r.Rate/ceiling)),6,2);
            Label(g,s.Valid?s.Rate.ToString("F2"):"—",329,y,113,57,19,s.Valid?Art.Aqua:Art.Muted,true,2);
            Label(g,r==null?"—":r.Rate.ToString("F2"),449,y,113,57,17,r==null?Art.Muted:Art.Blue,true,2);
            double? diff=report.Change(i);
            Color delta=!diff.HasValue||diff.Value==0?Art.Muted:diff.Value>0?Art.Aqua:Art.Gold;
            Label(g,report.Percent(i),564,y,115,57,16,delta,true,2);
            bool variable=s.Variable || (r!=null && r.Variable);
            string state=s.Valid?(variable?"Alta dispersión":"Correcto"):s.State;
            Color ink=s.Valid?(variable?Art.Gold:Art.Aqua):s.State=="Midiendo…"?Art.Blue:
                s.State.StartsWith("Error")?Art.Red:Art.Muted;
            Label(g,state,687,y,170,57,14,ink,true,1);
        }
        Art.Box(g,Art.Panel,32,449,836,47,8);
        Label(g,"Referencia",44,450,114,45,14,Art.Blue,true);
        Label(g,report.RefLabel,161,450,692,45,14,Art.White);
        Label(g,status,30,504,840,29,15,running?Art.Aqua:Art.White,true);
        Label(g,file,30,535,840,27,14,Art.Muted);
        Art.Box(g,Art.Line,32,571,836,1);
    }
    void Stop() {stop=true;run.Text="Deteniendo…";run.Enabled=false;}
    protected override void OnFormClosing(FormClosingEventArgs e) {
        if(running && e.CloseReason==CloseReason.UserClosing) {Stop();e.Cancel=true;return;}
        base.OnFormClosing(e);
    }
    void ShowReport() {
        using(Form dialog=new Form()) using(TextBox box=new TextBox()) {
            dialog.Text="Informe de Tensor Cores    /    3.0";dialog.ShowIcon=false;
            dialog.StartPosition=FormStartPosition.CenterParent;dialog.ClientSize=new Size(834,550);
            box.Font=new Font("Consolas",14,FontStyle.Regular,GraphicsUnit.Pixel);
            box.Multiline=true;box.ReadOnly=true;box.WordWrap=false;box.ScrollBars=ScrollBars.Both;
            box.BackColor=Art.Panel;box.ForeColor=Art.White;box.BorderStyle=BorderStyle.None;
            box.Text=report.Summary();box.Dock=DockStyle.Fill;box.Select(0,0);
            dialog.Controls.Add(box);dialog.ShowDialog(this);
        }
    }
    void SetReference(TensorReport r) {
        report.Reference=r;clear.Enabled=r!=null;copy.Text="Copiar informe";
        status=r==null?"Referencia eliminada.":("Referencia cargada   ·   "+r.Good+" formatos con resultados válidos.");
        if(finished) file="Comparación actualizada en pantalla. El informe guardado conserva la comparación original.";
        Invalidate();
    }
    void LoadReference() {
        using(var d=new OpenFileDialog()) {
            d.Title="Elegir una referencia de Tensor Cores";
            d.Filter="Resultados de Tensor Cores|Tensor-*.csv|Archivos CSV|*.csv";
            var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Resultados");
            if(Directory.Exists(dir)) d.InitialDirectory=dir;
            d.RestoreDirectory=true;d.CheckFileExists=true;
            if(d.ShowDialog(this)!=DialogResult.OK) return;
            try {SetReference(TensorReport.Load(d.FileName,card));}
            catch(Exception ex) {MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        }
    }
    void Post(Action f) {
        if(IsDisposed||!IsHandleCreated) return;
        try {BeginInvoke(f);} catch(InvalidOperationException) {}
    }
    void ShowRow(int i,Sample sample,string text) {
        var row=sample.Snapshot();
        Post(delegate {report.Rows[i]=row;status=text;Invalidate();});
    }
    void Start() {
        if(running) return;
        running=true;finished=false;stop=false;
        var job=new TensorReport(card){Reference=report.Reference};
        report=new TensorReport(card){Reference=job.Reference};
        run.Text="Detener";copy.Text="Copiar informe";
        copy.Enabled=view.Enabled=load.Enabled=clear.Enabled=false;
        status="Preparando la prueba";file="Mantén el mismo perfil de energía y evita otras cargas en la GPU.";
        Invalidate();
        ThreadPool.QueueUserWorkItem(delegate(object ignored) {
            for(int i=0;i<job.Rows.Length;i++) {
                var row=job.Rows[i];
                if(stop) {row.State="Omitido";continue;}
                row.State="Midiendo…";
                string prefix=(i+1)+" / 4    ·    ";
                try {
                    Gpu.RunTensor(card,row,delegate{return stop;},delegate(string s){ShowRow(i,row,prefix+s);});
                } catch(OperationCanceledException e) {row.State="Detenido";row.Message=e.Message;}
                  catch(Exception e) {row.State="Error CUDA";row.Message=e.Message;}
                ShowRow(i,row,prefix+row.Mode.Name+"   /   "+row.State);
            }
            string note;
            try {note="Resultados  /  "+job.Save(AppDomain.CurrentDomain.BaseDirectory)+"  ·  TXT y CSV";}
            catch(Exception e) {note="No se pudo guardar. Usa Copiar informe. "+e.Message;}
            Post(delegate {
                report=job;file=note;finished=true;running=false;
                status=(stop?"Prueba detenida":"Prueba finalizada")+"    ·    "+report.Good+" de 4 formatos verificados";
                bool noisy=false;
                foreach(var s in report.Rows) noisy|=s.Variable;
                status+=noisy?"    ·    Repite los formatos con dispersión alta.":report.Good<4?"    ·    Consulta Ver informe para más detalles.":"";
                run.Text="Repetir prueba";run.Enabled=load.Enabled=view.Enabled=copy.Enabled=true;
                clear.Enabled=job.Reference!=null;Invalidate();
            });
        });
    }
}
}
