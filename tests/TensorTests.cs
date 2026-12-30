// Tests for the CPU reference, PTX generation and saved results. No CUDA device is used.
using System;
using System.IO;
using System.Globalization;
using System.Threading;
namespace SmLab {
internal static class TensorQA {
    static int checks=0;
    static void Check(bool ok,string name) {
        if(!ok) throw new Exception(name);
        ++checks;
    }
    static void Refuse(string path,string csv,Adapter card,string label) {
        File.WriteAllText(path,csv);
        try {TensorReport.Load(path,card);}
        catch(InvalidDataException) {++checks;return;}
        throw new Exception("Invalid reference accepted: "+label);
    }
    static void Mock(Sample s,int sm,double time) {
        s.Checked=sm*1024*16*9;
        for(int i=0;i<9;i++) s.Ms[i]=time+(4-i)*0.01;
        s.Finish(sm);
    }
    static double Unpack(uint raw,string type) {
        int bits=type=="e4m3"?8:type=="tf32"?32:16;
        int mant=type=="e4m3"?3:type=="f16"?10:type=="bf16"?7:23;
        int exp=bits-1-mant;
        long mask=(1L<<bits)-1;
        long first=raw&mask;
        for(int i=bits;i<32;i+=bits) Check(((raw>>i)&mask)==first,"packed inputs");
        int exponent=(int)((first>>mant)&((1<<exp)-1)) - ((1<<(exp-1))-1);
        return (first>>(bits-1)==0?1:-1)*Math.Pow(2,exponent)*(1+(first&((1<<mant)-1))/(double)(1<<mant));
    }
    static void TestMode(Precision p) {
        string ptx=p.Kernel();
        Check(ptx.Contains(".target sm_"+p.Target) && ptx.Contains(".version "+p.Version),"target");
        Check(ptx.Split(new string[]{p.Code+" "},StringSplitOptions.None).Length==17,"16 MMA per loop");
        Check(ptx.Split(new string[]{"st.global.v4.f32"},StringSplitOptions.None).Length==5,"output count");
        Check(Unpack(p.One,p.Type)==1 && Unpack(p.Half,p.Type)==0.5 && Unpack(p.One^p.Sign,p.Type)==-1,"operands");
        var data=new float[16384];
        for(int sample=0;sample<9;sample++) {
            double a=Unpack((sample&1)==0?p.One:p.Half,p.Type);
            double b=Unpack((sample&2)==0?p.One:p.One^p.Sign,p.Type);
            float sum=0;
            for(int j=0;j<4096*4;j++) sum+=(float)(a*b*p.K);
            for(int j=0;j<data.Length;j++) data[j]=j+sum;
            Check(TensorMath.Mismatches(data,p,1,sample)==0,"independent CPU output");
            data[0]=Single.NaN;data[16383]+=1;
            Check(TensorMath.Mismatches(data,p,1,sample)==2,"unwritten and corrupt words");
        }
        var x=new Sample(p);Mock(x,76,6.0);
        Check(x.Valid && !x.Variable && x.Min<x.Rate && x.Max>x.Rate && x.Ms[0]>x.Ms[8],"median");
        x.Ms[1]=0.5;x.Finish(76);Check(x.Variable,"noisy result");
        x.Bad=1;x.Finish(76);Check(!x.Valid,"error");
        x.Bad=0;x.Checked--;x.Finish(76);Check(!x.Valid,"missing data");
    }
    static void Main() {
        var modes=Precision.For(89);
        Check(Precision.For(75)[0].K==8 && Precision.For(75)[0].ARegs==2,"Turing");
        Check(modes[0].K==16 && modes[1].K==16 && modes[2].K==8 && modes[3].K==32,"Ada");
        Check(TensorMath.Ops(modes[0],76)==652835028992L && TensorMath.Ops(modes[2],76)==326417514496L,"FLOP count");
        Check(Math.Abs(TensorMath.Tflops(modes[3],76,10)-130.5670057984)<1e-10,"TFLOPS scaling");
        Check(TensorMath.WordCount(76)*9==11206656,"word count");
        foreach(double t in new double[]{0,-1,Double.NaN,Double.PositiveInfinity}) {
            try {TensorMath.Tflops(modes[2],1,t);throw new Exception("invalid time");}
            catch(InvalidDataException) {++checks;}
        }
        foreach(var m in modes) TestMode(m);
        TestMode(Precision.For(75)[0]);
        var old=new Adapter{Name="Simulated GPU",Count=76,Bus="0000:01:00.0",Major=8,Minor=9,Api=13050};
        var other=new Adapter{Name=old.Name,Count=80,Bus=old.Bus,Major=8,Minor=9,Api=13040};
        var no=new Sample(modes[3]);
        Gpu.RunTensor(new Adapter{Major=8,Minor=6},no,delegate{return false;},null);
        Check(no.State=="No compatible" && !no.Valid,"unsupported");
        try {Gpu.RunTensor(old,new Sample(modes[0]),delegate{return true;},null);throw new Exception("cancel");}
        catch(OperationCanceledException) {++checks;}
        Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("es-ES");
        string dir=Path.Combine("build","qa-"+Guid.NewGuid().ToString("N"));
        var r=new TensorReport(old);
        for(int i=0;i<3;i++) Mock(r.Rows[i],76,8.5+i);
        r.Rows[3].State="Error CUDA";
        string name=r.Save(dir);
        string file=Path.Combine(dir,"Resultados",name+".csv");
        Check(File.ReadAllText(Path.ChangeExtension(file,"txt"))==r.Summary(),"saved report");
        string raw=File.ReadAllText(file);
        Thread.CurrentThread.CurrentCulture=CultureInfo.GetCultureInfo("en-US");
        var ab=new TensorReport(other){Reference=TensorReport.Load(file,other)};
        for(int i=0;i<4;i++) Mock(ab.Rows[i],80,8.5+i);
        Check(ab.Reference.Good==3 && ab.RefLabel.Contains("distinta"),"compatible even if SM count changes");
        Check(Math.Abs(ab.Change(0).Value-100.0*4/76)<1e-8 && !ab.Change(3).HasValue,"A/B");
        ab.Rows[2].State="Error";Check(!ab.Change(2).HasValue,"exclude failed measurements");
        string probe=Path.Combine(dir,"invalid.csv");
        Refuse(probe,raw.Replace("0000:01","0000:02"),other,"PCI");
        Refuse(probe,raw.Replace(old.Name,"Another"),other,"name");
        Refuse(probe,raw.Replace(";8.9;",";8.6;"),other,"CC");
        Refuse(probe,raw.Replace(TensorReport.Protocol,"older"),other,"protocol");
        Refuse(probe,raw.Replace("FP16","BF16"),other,"duplicate");
        Refuse(probe,raw.Replace(";11206656;0;",";11206656;1;"),other,"mismatch");
        Refuse(probe,raw.Replace(";8.5;",";NaN;"),other,"bad time");
        Refuse(probe,raw.Replace(";8.5;",";88.5;"),other,"modified median");
        Refuse(probe,raw.Replace(";8.5;",";0;"),other,"zero");
        Refuse(probe,new TensorReport(old).Csv(),other,"empty reference");
        Refuse(probe,raw.Substring(0,200),other,"truncated");
        Refuse(probe,new string('X',65537),other,"size");
        Check(r.Save(dir)!=name,"unique path");
        Console.WriteLine("OK: "+checks+" CPU checks, no GPU access");
    }
}
}
