// Tukaram CUDA SM 3.0 • Tensor Core microbenchmark for Windows x64.
// Dense warp-level MMA with FP32 accumulators. No firmware or tuning access.
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SmLab {
internal sealed class Precision {
    public readonly string Name, Type, Version, Target;
    public readonly int K, Min, ARegs, BRegs;
    public readonly uint One, Half, Sign;
    Precision(string name, string type, string version, string target, int min,
              int k, uint one, uint half, uint sign) {
        Name=name;Type=type;Version=version;Target=target;Min=min;K=k;
        One=one;Half=half;Sign=sign;
        ARegs=type=="f16"&&k==8?2:4; BRegs=ARegs/2;
    }
    public static Precision[] For(int cc) {
        return new Precision[]{
            new Precision("FP16","f16",cc<80?"6.5":"7.0",cc<80?"75":"80",75,cc<80?8:16,
                          0x3c003c00,0x38003800,0x80008000),
            new Precision("BF16","bf16","7.0","80",80,16,0x3f803f80,0x3f003f00,0x80008000),
            new Precision("TF32","tf32","7.0","80",80,8,0x3f800000,0x3f000000,0x80000000),
            new Precision("FP8","e4m3","8.4","89",89,32,0x38383838,0x30303030,0x80808080)
        };
    }
    public string Shape {get{return "m16n8k"+K;}}
    public string Code {get{return "mma.sync.aligned."+Shape+".row.col.f32."+Type+"."+Type+".f32";}}
    public string Profile {get{return "PTX "+Version+" / sm_"+Target;}}
    static string Regs(string stem,int start,int n) {
        string[] names=new string[n];
        for(int i=0;i<n;++i) names[i]="%"+stem+(start+i);
        return "{"+String.Join(", ",names)+"}";
    }
    // Register operands are supplied at runtime. Four independent accumulators per warp.
    public string Kernel() {
        var b=new StringBuilder();
        b.AppendLine(".version "+Version);
        b.AppendLine(".target sm_"+Target);
        b.AppendLine(".address_size 64");
        b.AppendLine(".visible .entry tensor_test(");
        b.AppendLine("  .param .u64 dst, .param .u32 loops, .param .u32 factor_a, .param .u32 factor_b)");
        b.AppendLine("{");
        b.AppendLine(" .reg .b32 %i<8>, %a<4>, %b<2>;");
        b.AppendLine(" .reg .b64 %ptr<4>;");
        b.AppendLine(" .reg .f32 %c<16>;");
        b.AppendLine(" .reg .pred %again;");
        b.AppendLine(" ld.param.u64 %ptr0, [dst];");
        b.AppendLine(" ld.param.u32 %i0, [loops];");
        b.AppendLine(" mov.u32 %i1, %ctaid.x;");
        b.AppendLine(" mov.u32 %i2, %ntid.x;");
        b.AppendLine(" mov.u32 %i3, %tid.x;");
        b.AppendLine(" mad.lo.u32 %i4, %i1, %i2, %i3;");
        b.AppendLine(" mul.wide.u32 %ptr1, %i4, 64;");
        b.AppendLine(" cvta.to.global.u64 %ptr2, %ptr0;");
        b.AppendLine(" add.u64 %ptr3, %ptr2, %ptr1;");
        for(int i=0;i<ARegs;i++) b.AppendLine(" ld.param.b32 %a"+i+", [factor_a];");
        for(int i=0;i<BRegs;i++) b.AppendLine(" ld.param.b32 %b"+i+", [factor_b];");
        b.AppendLine(" and.b32 %i5, %i4, 1023;");
        b.AppendLine(" shl.b32 %i5, %i5, 4;");
        for(int i=0;i<TensorMath.Words;i++) {
            b.AppendLine(" add.u32 %i6, %i5, "+i+";");
            b.AppendLine(" cvt.rn.f32.u32 %c"+i+", %i6;");
        }
        b.AppendLine("L_MMA:");
        for(int j=0;j<TensorMath.Repeats;j++) {
            for(int i=0;i<TensorMath.Chains;i++) {
                string acc=Regs("c",4*i,4);
                b.AppendLine(" "+Code+" "+acc+", "+Regs("a",0,ARegs)+", "+Regs("b",0,BRegs)+", "+acc+";");
            }
        }
        b.AppendLine(" add.u32 %i0, %i0, -1;");
        b.AppendLine(" setp.ne.u32 %again, %i0, 0;");
        b.AppendLine(" @%again bra L_MMA;");
        for(int i=0;i<4;i++) b.AppendLine(" st.global.v4.f32 [%ptr3+"+(16*i)+"], "+Regs("c",4*i,4)+";");
        b.AppendLine(" ret;");
        b.AppendLine("}");
        return b.ToString();
    }
}
internal static class TensorMath {
    public const int Block=128, BlocksPerSm=8, Chains=4, Repeats=4, Words=16, Loops=4096, Samples=9;
    public static int Threads(int sm) {return checked(Block*BlocksPerSm*sm);}
    public static int WordCount(int sm) {return checked(Threads(sm)*Words);}
    public static long Ops(Precision p,int sm) {
        // 2 FLOP per FMA. An instruction is counted once per warp, not once per thread.
        return checked(2L*16*8*p.K*(Threads(sm)/32)*Loops*Repeats*Chains);
    }
    public static int Delta(Precision p,int sample) {
        int sign=(sample&2)==0?1:-1;
        return sign*(p.K*Loops*Repeats)/((sample&1)==0?1:2);
    }
    public static int Mismatches(float[] gpu,Precision p,int sm,int sample) {
        if(gpu.Length!=WordCount(sm)) throw new InvalidDataException("Tamaño de muestra inesperado.");
        int add=Delta(p,sample), errors=0;
        for(int j=0;j<gpu.Length;j++) if(gpu[j]!=(float)((j&16383)+add)) ++errors;
        return errors;
    }
    public static double Tflops(Precision p,int sm,double millis) {
        if(!(millis>0)||Double.IsInfinity(millis)) throw new InvalidDataException("Tiempo CUDA inválido.");
        return Ops(p,sm)/millis/1e9;
    }
    public static double Median(double[] values) {
        if(values.Length!=Samples) throw new InvalidDataException("Número de medidas inesperado.");
        double[] x=(double[])values.Clone(); Array.Sort(x); return x[Samples/2];
    }
}
internal sealed class Sample {
    public Precision Mode;
    public string State="Pendiente", Message="";
    public double Rate,Min,Max;
    public int Bad,Checked;
    public double[] Ms=new double[TensorMath.Samples];
    public bool Valid {get{return State=="OK" && Rate>0 && Bad==0;}}
    public bool Variable {get{return Valid && (Max-Min)/Rate>0.10;}}
    public Sample(Precision mode) {Mode=mode;}
    public void Finish(int sm) {
        if(Bad>0 || Checked!=TensorMath.WordCount(sm)*TensorMath.Samples) {
            State="Error de cálculo"; Message="La comparación con la CPU ha fallado o quedó incompleta.";return;
        }
        double[] times=(double[])Ms.Clone(); Array.Sort(times);
        Min=TensorMath.Tflops(Mode,sm,times[times.Length-1]);
        Max=TensorMath.Tflops(Mode,sm,times[0]);
        Rate=TensorMath.Tflops(Mode,sm,TensorMath.Median(times));
        State="OK";
    }
    public Sample Snapshot() {var c=(Sample)MemberwiseClone();c.Ms=(double[])Ms.Clone();return c;}
}

internal static partial class Gpu {
    [DllImport(Lib,ExactSpelling=true)] static extern int cuEventCreate(out IntPtr ev,uint flags);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuEventRecord(IntPtr ev,IntPtr stream);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuEventSynchronize(IntPtr ev);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuEventElapsedTime(out float ms,IntPtr start,IntPtr end);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuEventDestroy_v2(IntPtr ev);

    static void CheckStop(Func<bool> stop) {
        if(stop()) throw new OperationCanceledException("Prueba detenida.");
    }
    static double Timed(Precision p,int sm,int sample,ulong output,IntPtr fn,IntPtr[] args,IntPtr start,IntPtr end) {
        Marshal.WriteInt64(args[0],unchecked((long)output));
        Marshal.WriteInt32(args[1],TensorMath.Loops);
        Marshal.WriteInt32(args[2],unchecked((int)((sample&1)==0?p.One:p.Half)));
        Marshal.WriteInt32(args[3],unchecked((int)((sample&2)==0?p.One:(p.One^p.Sign))));
        Check(cuEventRecord(start,IntPtr.Zero),"Evento de inicio");
        Check(cuLaunchKernel(fn,(uint)(sm*TensorMath.BlocksPerSm),1,1,TensorMath.Block,1,1,
                             0,IntPtr.Zero,args,IntPtr.Zero),"Ejecución "+p.Name);
        Check(cuEventRecord(end,IntPtr.Zero),"Evento final");
        Check(cuEventSynchronize(end),"Espera del evento");
        float ms;
        Check(cuEventElapsedTime(out ms,start,end),"Cronómetro CUDA");
        if(!(ms>0) || Single.IsInfinity(ms)) throw new InvalidDataException("Tiempo CUDA inválido.");
        return ms;
    }
    public static void RunTensor(Adapter a,Sample row,Func<bool> stop,Action<string> progress) {
        Precision p=row.Mode;
        if(a.CC<p.Min) {
            row.State="No compatible";
            row.Message="Este perfil requiere CC "+(p.Min/10)+"."+(p.Min%10)+" o superior.";
            return;
        }
        CheckStop(stop);
        progress("Compilando "+p.Name+"   /   "+p.Profile);
        int device;
        Check(cuInit(0),"Inicialización de CUDA");
        Adapter actual=Info(a.Index,out device);
        if(a.Name!=actual.Name || a.Bus!=actual.Bus || a.CC!=actual.CC || a.Count!=actual.Count)
            throw new InvalidOperationException("La lista de GPU ha cambiado. Vuelve a abrir la aplicación.");
        int n=TensorMath.WordCount(a.Count);
        uint bytes=checked((uint)n*4u);
        var buffer=new float[n];
        IntPtr ctx,mod=IntPtr.Zero,fn,start=IntPtr.Zero,end=IntPtr.Zero,arg=IntPtr.Zero;
        bool retained=false,pushed=false,loaded=false,allocated=false,started=false,ended=false;
        ulong memory=0;
        var pin=default(GCHandle);
        var cleanup=new Report();
        try {
            Check(cuDevicePrimaryCtxRetain(out ctx,device),"Contexto de CUDA");
            retained=true;
            Check(cuCtxPushCurrent_v2(ctx),"Activación del contexto");
            pushed=true;
            Check(cuModuleLoadData(out mod,Encoding.ASCII.GetBytes(p.Kernel()+"\0")),"Compilación "+p.Profile);
            loaded=true;
            Check(cuModuleGetFunction(out fn,mod,"tensor_test"),"Selección del cálculo");
            Check(cuMemAlloc_v2(out memory,new UIntPtr(checked(bytes*TensorMath.Samples))),"Reserva de resultados");
            allocated=true;
            Check(cuEventCreate(out start,0),"Crear evento inicial");
            started=true;
            Check(cuEventCreate(out end,0),"Crear evento final");
            ended=true;
            pin=GCHandle.Alloc(buffer,GCHandleType.Pinned);
            arg=Marshal.AllocHGlobal(24);
            IntPtr[] args={arg,IntPtr.Add(arg,8),IntPtr.Add(arg,12),IntPtr.Add(arg,16)};
            progress("Calentamiento   /   "+p.Name);
            double warm=0;
            for(int i=0;i<48 && (i<4||warm<150);i++) {
                CheckStop(stop);
                warm+=Timed(p,a.Count,i,memory,fn,args,start,end);
            }
            // Invalidate all slots including the warm-up result. Every launch has its own output.
            Check(cuMemsetD32_v2(memory,UInt32.MaxValue,new UIntPtr(checked((uint)n*TensorMath.Samples))),"Preparar resultados");
            progress("Midiendo "+p.Name+"   /   "+TensorMath.Samples+" muestras");
            for(int i=0;i<TensorMath.Samples;i++) {
                CheckStop(stop);
                row.Ms[i]=Timed(p,a.Count,i,memory+bytes*(ulong)i,fn,args,start,end);
            }
            progress("Verificando "+p.Name+" con la CPU");
            for(int i=0;i<TensorMath.Samples;i++) {
                CheckStop(stop);
                Check(cuMemcpyDtoH_v2(pin.AddrOfPinnedObject(),memory+bytes*(ulong)i,new UIntPtr(bytes)),"Leer resultados");
                row.Bad+=TensorMath.Mismatches(buffer,p,a.Count,i);
                row.Checked+=n;
            }
            row.Finish(a.Count);
        } finally {
            if(arg!=IntPtr.Zero) Marshal.FreeHGlobal(arg);
            if(pin.IsAllocated) pin.Free();
            if(ended) Note(cleanup,cuEventDestroy_v2(end),"Evento final");
            if(started) Note(cleanup,cuEventDestroy_v2(start),"Evento inicial");
            if(allocated) Note(cleanup,cuMemFree_v2(memory),"VRAM");
            if(loaded) Note(cleanup,cuModuleUnload(mod),"Módulo");
            if(pushed) {IntPtr old;Note(cleanup,cuCtxPopCurrent_v2(out old),"Contexto");}
            if(retained) Note(cleanup,Release(device),"Contexto primario");
            if(!String.IsNullOrEmpty(cleanup.Cleanup)) {
                row.State="Error de cierre";row.Message="CUDA · "+cleanup.Cleanup;
            }
        }
    }
}

internal sealed class TensorReport {
    public const string Protocol="TSM3-MMA-1";
    const string Header="protocolo;fecha;gpu;pci;cc;sm;api_cuda;formato;k;estado;valores;errores;tflops;min;max;ms1;ms2;ms3;ms4;ms5;ms6;ms7;ms8;ms9;ref_tflops;cambio_pct";
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    public readonly Adapter Card;
    public readonly Sample[] Rows;
    public DateTimeOffset When=DateTimeOffset.Now;
    public TensorReport Reference;
    public TensorReport(Adapter a) {
        Card=a;var modes=Precision.For(a.CC); Rows=new Sample[modes.Length];
        for(int i=0;i<Rows.Length;i++) Rows[i]=new Sample(modes[i]);
    }
    public int Good {get{int n=0;foreach(var row in Rows) if(row.Valid) n++;return n;}}
    public bool HasRef(int i) {return Reference!=null && Reference.Rows[i].Valid;}
    public double? Change(int i) {
        if(!HasRef(i)||!Rows[i].Valid) return null;
        return 100.0*(Rows[i].Rate/Reference.Rows[i].Rate-1);
    }
    public string Percent(int i) {
        var c=Change(i);return c.HasValue?c.Value.ToString("+0.00;-0.00;0.00")+" %":"—";
    }
    public string Stamp {get{return When.ToString("yyyy-MM-dd HH:mm:ss zzz",Inv);}}
    public string RefLabel {
        get {
            if(Reference==null) return "Sin referencia. Para comparar, carga el CSV de una medición anterior.";
            return Reference.Stamp+"    /    "+Reference.Card.Count+" SM    /    CUDA "+Reference.Card.ApiLabel+
                (Card.Count!=Reference.Card.Count || Card.Api!=Reference.Card.Api?"    ·    Configuración distinta":"");
        }
    }
    public string Summary() {
        var t=new StringBuilder();
        t.AppendLine("TUKARAM  /  ÉPICA DIGITAL  /  CUDA SM 3.0     •     TENSOR CORES");
        t.AppendLine(Stamp+"    /    "+Protocol);
        t.AppendLine(Card.ToString());
        t.AppendLine(Card.Details);
        t.AppendLine("Referencia    "+RefLabel);
        t.AppendLine("Formatos verificados    "+Good+" de "+Rows.Length);
        for(int i=0;i<Rows.Length;i++) {
            var s=Rows[i];
            t.AppendLine();
            t.AppendLine(s.Mode.Name+(s.Mode.Name=="FP8"?" E4M3":"")+"   /   "+s.Mode.Shape+"   /   "+s.Mode.Profile+"   /   "+s.State);
            if(s.Message!="") t.AppendLine(s.Message);
            t.AppendLine("Valores cotejados    "+s.Checked.ToString("N0")+"    Diferencias    "+s.Bad.ToString("N0"));
            if(!s.Valid) continue;
            t.AppendLine(String.Format("Mediana    {0:F3} TFLOPS    Mínimo    {1:F3}    Máximo    {2:F3}",s.Rate,s.Min,s.Max));
            if(HasRef(i)) {
                t.AppendLine("Referencia    "+Reference.Rows[i].Rate.ToString("F3")+" TFLOPS    Cambio    "+Percent(i));
                if(Reference.Rows[i].Variable) t.AppendLine("Dispersión alta en la referencia.");
            }
            if(s.Variable) t.AppendLine("Dispersión alta. Repite con las mismas condiciones de carga y potencia.");
            t.Append("Tiempos (ms)   ");
            foreach(double v in s.Ms) t.Append(" "+v.ToString("F5"));
            t.AppendLine();
            t.AppendLine("FLOP por muestra    "+TensorMath.Ops(s.Mode,Card.Count).ToString("N0"));
        }
        t.AppendLine();
        t.AppendLine("MMA densa con acumulación FP32. 2 FLOP por FMA. Se mide el kernel con eventos CUDA.");
        t.AppendLine("Mediana de 9 lanzamientos tras calentar. Se excluyen compilación, transferencias y validación.");
        t.AppendLine("Dispersión alta si el rango supera el 10 % de la mediana. Solo se comparan formatos válidos.");
        t.AppendLine("Los SM indicados aquí son los declarados por CUDA. La verificación por SM se ejecuta aparte.");
        t.AppendLine("El rendimiento de esta operación no predice por sí solo FPS ni velocidad de aplicaciones.");
        return t.ToString();
    }
    static string Num(double n) {return n.ToString("R",Inv);}
    public string Csv() {
        var b=new StringBuilder();b.AppendLine(Header);
        for(int i=0;i<Rows.Length;i++) {
            var s=Rows[i];
            var fields=new List<string>{Protocol,When.ToString("o",Inv),Card.Name,Card.Bus,Card.Level,
                Card.Count.ToString(Inv),Card.Api.ToString(Inv),s.Mode.Name,s.Mode.K.ToString(Inv),s.State,
                s.Checked.ToString(Inv),s.Bad.ToString(Inv),s.Valid?Num(s.Rate):"",s.Valid?Num(s.Min):"",s.Valid?Num(s.Max):""};
            foreach(double v in s.Ms) fields.Add(v>0?Num(v):"");
            fields.Add(HasRef(i)?Num(Reference.Rows[i].Rate):"");
            double? delta=Change(i);fields.Add(delta.HasValue?Num(delta.Value):"");
            b.AppendLine(String.Join(";",fields.ToArray()));
        }
        return b.ToString();
    }
    static void Require(bool good) {
        if(!good) throw new InvalidDataException("CSV incompleto o incompatible. Elige un CSV de Tensor Cores de la versión 3.0.");
    }
    static double Positive(string value) {
        double n;
        Require(Double.TryParse(value,NumberStyles.Float,Inv,out n) && n>0 && !Double.IsInfinity(n));
        return n;
    }
    public static TensorReport Load(string path,Adapter a) {
        string[] lines;
        using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
            Require(file.Length>0 && file.Length<=65536);
            using(var reader=new StreamReader(file,Encoding.UTF8,true)) {
                lines=reader.ReadToEnd().TrimEnd('\r','\n').Replace("\r","").Split('\n');
            }
        }
        Require(lines.Length==5 && lines[0]==Header);
        var card=new Adapter{Index=a.Index,Name=a.Name,Bus=a.Bus,Major=a.Major,Minor=a.Minor};
        var r=new TensorReport(card);
        for(int i=0;i<4;i++) {
            string[] f=lines[i+1].Split(';');
            Require(f.Length==26 && f[0]==Protocol);
            if(f[2]!=a.Name || f[3]!=a.Bus || f[4]!=a.Level)
                throw new InvalidDataException("La referencia corresponde a otro modelo, bus PCI o capacidad CUDA.");
            if(i==0) {
                Require(DateTimeOffset.TryParseExact(f[1],"o",Inv,DateTimeStyles.None,out r.When));
                Require(Int32.TryParse(f[5],NumberStyles.None,Inv,out card.Count) && card.Count>0 && card.Count<=4096);
                Require(Int32.TryParse(f[6],NumberStyles.None,Inv,out card.Api) && card.Api>0);
            }
            var s=r.Rows[i];
            Require(f[1]==r.When.ToString("o",Inv) && f[5]==card.Count.ToString(Inv) && f[6]==card.Api.ToString(Inv));
            Require(f[7]==s.Mode.Name && f[8]==s.Mode.K.ToString(Inv));
            if(f[9]!="OK") {Require(f[12]=="" && f[13]=="" && f[14]=="");s.State="Sin medida";continue;}
            Require(a.CC>=s.Mode.Min && f[11]=="0");
            s.Checked=TensorMath.WordCount(card.Count)*TensorMath.Samples;
            Require(f[10]==s.Checked.ToString(Inv));
            for(int j=0;j<s.Ms.Length;j++) {
                double ms=Positive(f[15+j]);
                Require(ms>=0.000001 && ms<60000);s.Ms[j]=ms;
            }
            s.Finish(card.Count);
            Require(Math.Abs(Positive(f[12])/s.Rate-1)<1e-8 && Math.Abs(Positive(f[13])/s.Min-1)<1e-8
                    && Math.Abs(Positive(f[14])/s.Max-1)<1e-8);
        }
        if(r.Good==0) throw new InvalidDataException("La referencia no contiene mediciones válidas.");
        return r;
    }
    public string Save(string root) {
        string dir=Path.Combine(root,"Resultados");Directory.CreateDirectory(dir);
        string name="Tensor-GPU"+Card.Index+"-"+When.ToString("yyyyMMdd-HHmmss",Inv)+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
        string file=Path.Combine(dir,name);
        File.WriteAllText(file+".txt",Summary(),new UTF8Encoding(true));
        File.WriteAllText(file+".csv",Csv(),new UTF8Encoding(true));
        return name;
    }
}
}
