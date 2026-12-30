// Tukaram Épica Digital • Verificación de SM • CUDA 3.0
// Aplicación portátil para Windows x64. No se requieren permisos de administrador.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
[assembly: AssemblyTitle("Tukaram · CUDA SM y Tensor Cores")]
[assembly: AssemblyVersion("3.0.0.0")]
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace SmLab {
internal sealed class Adapter {
    public int Index, Count, Major, Minor, Api;
    public string Name="", Bus="";
    public ulong Bytes;
    public int CC {get {return Major*10+Minor;}}
    public string Level {get {return Major+"."+Minor;}}
    public string ApiLabel {get{return (Api/1000)+"."+((Api%1000)/10);}}
    public string Family {
        get {
            switch(CC) {
                case 50: case 52: case 53: return "Maxwell";
                case 60: case 61: case 62: return "Pascal";
                case 70: case 72: return "Volta";
                case 75: return "Turing";
                case 80: case 86: case 87: return "Ampere";
                case 89: return "Ada Lovelace";
                case 90: return "Hopper";
                case 100: case 103: case 110: case 120: case 121: return "Blackwell";
                default: return "CUDA";
            }
        }
    }
    public string Ptx {
        get {
            if(CC>=90) return "7.8|90";
            if(CC>=89) return "7.8|89";
            if(CC>=86) return "7.1|86";
            if(CC>=80) return "7.0|80";
            if(CC>=75) return "6.3|75";
            if(CC>=70) return "6.0|70";
            if(CC>=60) return "5.0|60";
            if(CC>=50) return "4.0|50";
            throw new NotSupportedException("Se necesita capacidad de cómputo CUDA 5.0 o posterior.");
        }
    }
    public string Details {
        get {return Family+"   ·   CC "+Level+"   ·   "+(Bytes/1048576UL).ToString("N0")+" MiB   ·   PCI "+Bus+"   ·   CUDA "+ApiLabel;}
    }
    public override string ToString() {
        return "GPU "+Index+"    "+Name+"    ·    "+Count+" SM    ·    "+Bus;
    }
}
internal sealed class Row {
    public readonly uint Id;
    public int Good, Bad, Rounds, LastRound = -1;
    public bool Verified { get {return Good>=128 && Bad==0 && Rounds>=3;} }
    public Row(uint id) {Id=id;}
}
[StructLayout(LayoutKind.Explicit)]
internal struct FloatWord {
    [FieldOffset(0)] public float Value;
    [FieldOffset(0)] public uint Bits;
    public static uint Raw(uint sum) { FloatWord u = new FloatWord(); u.Value = (float)sum; return u.Bits; }
}
internal sealed class Report {
    public const int Blocks = 8192, Lanes=32, N=Blocks*Lanes;
    public int Passes=12;
    public Adapter Card;
    public readonly SortedDictionary<uint,Row> Rows = new SortedDictionary<uint,Row>();
    public string Problem="", Cleanup="";
    public int Declared, Completed, Checked, Errors, Changed, Invalid, IntErrors, FloatErrors;
    public DateTime Started = DateTime.Now;
    public int Verified {
        get { int n=0; foreach(Row x in Rows.Values) if(x.Verified) ++n; return n; }
    }
    public bool Complete {
        get { return Problem=="" && Cleanup=="" && Completed==Passes && Checked==N*Passes
            && Errors==0 && Invalid==0 && Verified==Declared && Rows.Count==Declared && Declared>0; }
    }
    public string Conclusion {
        get {
            if(Problem!="") return "Prueba interrumpida";
            if(Errors>0) return "Diferencias de cálculo";
            if(Invalid>0) return "Muestras inválidas";
            if(Complete) return "Cobertura completa";
            return "Resultado parcial";
        }
    }
    public string Explain() {
        if(Problem!="") return Problem;
        if(Errors>0) return "Hay cálculos que difieren de la referencia CPU. Revisa el informe antes de sacar conclusiones.";
        if(Cleanup!="") return "CUDA avisó de un error al liberar recursos. Consulta el informe.";
        if(Invalid>0) return "Hay identificadores inválidos. Revisa el informe y repite la medición.";
        if(!Complete) return "El muestreo no permite confirmar todos los SM. Repite con las demás aplicaciones de GPU cerradas.";
        return String.Format("Los {0} SM declarados superaron esta carga breve. Esto no certifica estabilidad prolongada.",Declared);
    }
    // Referencia escalar, íntegramente en enteros. Todos los resultados FP32
    // de la GPU son enteros exactos menores que 2^24 en cada iteración.
    public static void Expected(uint index, uint salt, out uint word, out uint sum) {
        unchecked {
            word=index ^ salt;
            sum=word & 255u;
            for(uint j=1; j<=32; ++j) {
                word=word*1664525u+1013904223u;
                word^=j;
                sum+=(word & 63u)*j;
            }
        }
    }
    public void Process(uint[] data, uint salt, int pass) {
        if(pass!=Completed || data.Length!=N*4) throw new InvalidOperationException("Trama CUDA incompleta.");
        for(int i=0,k=0; i<N; i++,k+=4) {
            uint a=data[k], b=data[k+1], w,s;
            Expected((uint)i,salt,out w,out s);
            bool match=(data[k+2]==w && data[k+3]==FloatWord.Raw(s));
            Checked++;
            if(!match) {
                Errors++;
                if(data[k+2]!=w) IntErrors++;
                if(data[k+3]!=FloatWord.Raw(s)) FloatErrors++;
            }
            if(a==uint.MaxValue || b==uint.MaxValue) {Invalid++;continue;}
            if(a!=b) {Changed++;continue;}
            Row row;
            if(!Rows.TryGetValue(a,out row)) {row=new Row(a);Rows.Add(a,row);}
            if(match) {
                row.Good++;
                if(row.LastRound!=pass) {row.LastRound=pass;row.Rounds++;}
            } else row.Bad++;
        }
        Completed++;
    }
    public string Summary() {
        var b = new StringBuilder();
        b.AppendLine("TUKARAM  /  ÉPICA DIGITAL  /  CUDA SM 3.0");
        b.AppendLine(Started.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));
        b.AppendLine();
        b.AppendLine(Conclusion.ToUpperInvariant());
        b.AppendLine(Explain());
        b.AppendLine();
        b.AppendLine("SM declarados por CUDA     "+(Declared>0?Declared.ToString():"Sin lectura"));
        b.AppendLine("ID de SM observados        "+Rows.Count);
        b.AppendLine("SM con cálculo verificado  "+Verified);
        b.AppendLine("Rondas completadas         "+Completed+" de "+Passes);
        b.AppendLine("Resultados contrastados    "+Checked);
        b.AppendLine("Hilos con diferencias      "+Errors);
        b.AppendLine("Diferencias INT32          "+IntErrors);
        b.AppendLine("Diferencias FP32           "+FloatErrors);
        b.AppendLine("Cambios de ID descartados  "+Changed);
        b.AppendLine("Identificadores inválidos  "+Invalid);
        b.AppendLine();
        if(Card!=null) {
            b.AppendLine("Dispositivo          GPU "+Card.Index+"  /  "+Card.Name);
            b.AppendLine("Arquitectura         "+Card.Family+"  /  CC "+Card.Level);
            b.AppendLine("Memoria CUDA         "+(Card.Bytes/1048576UL)+" MiB");
            b.AppendLine("Bus PCI              "+Card.Bus);
            b.AppendLine("API CUDA             "+Card.ApiLabel);
            if(Card.CC>=50) b.AppendLine("Perfil PTX           "+Card.Ptx.Replace("|"," / sm_"));
        }
        if(Cleanup!="") b.AppendLine("Aviso de CUDA       "+Cleanup);
        b.AppendLine();
        b.AppendLine("ID de SM     Correctos     Diferencias     Rondas válidas     Resultado");
        foreach(Row x in Rows.Values) b.AppendFormat("{0,-13}{1,-14}{2,-16}{3,-19}{4}\r\n",x.Id,x.Good,x.Bad,x.Rounds,x.Bad>0?"ERROR":x.Verified?"OK":"PARCIAL");
        b.AppendLine();
        b.AppendLine("Una muestra por hilo. Se compara aritmética INT32 y FP32 con la CPU.");
        b.AppendLine("Cada SM verificado acumula al menos 128 resultados válidos en 3 o más rondas,");
        b.AppendLine("con el mismo ID antes y después del cálculo y sin diferencias atribuidas.");
        b.AppendLine("Los ID de SM son lógicos y pueden tener huecos. No se asignan a GPC concretos.");
        b.AppendLine("La prueba no identifica fusibles, no activa SM ni mide Tensor Cores o FPS.");
        b.AppendLine("El número de SM corresponde a la GPU visible para CUDA, no al máximo físico del chip.");
        return b.ToString();
    }
    public string Csv() {
        var b=new StringBuilder("gpu;pci;cc;sm_declarados;sm_id;correctos;diferencias;rondas_validas;estado\r\n");
        foreach(Row x in Rows.Values) {
            b.AppendFormat(CultureInfo.InvariantCulture,"{0};{1};{2};{3};{4};{5};{6};{7};{8}\r\n",Card.Index,Card.Bus,
                "CC "+Card.Level,Declared,x.Id,x.Good,x.Bad,x.Rounds,x.Bad>0?"ERROR":x.Verified?"OK":"PARCIAL");
        }
        return b.ToString();
    }
    static void WriteNew(string path,string body) {
        using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream,new UTF8Encoding(true))) writer.Write(body);
    }
    public string Save(string root) {
        string dir=Path.Combine(root,"Resultados");
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"GPU"+Card.Index+"-"+Started.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)
                                 +"-"+Guid.NewGuid().ToString("N").Substring(0,6));
        WriteNew(file+".txt",Summary());
        if(Rows.Count>0) {
            try { WriteNew(file+".csv",Csv()); }
            catch(Exception e) {return "TXT guardado. CSV pendiente. "+e.Message;}
        }
        return "Resultados\\"+Path.GetFileName(file)+(Rows.Count>0?"    ·    TXT y CSV":"    ·    TXT");
    }
}
internal static partial class Gpu {
    // La biblioteca nvcuda se resuelve en System32 por la directiva del ensamblado.
    const string Lib="nvcuda.dll";
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceGetCount(out int n);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceGet(out int d,int ordinal);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceGetPCIBusId([Out]StringBuilder buffer,int bytes,int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceTotalMem_v2(out UIntPtr bytes,int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDevicePrimaryCtxRelease(int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuInit(uint flags);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDriverGetVersion(out int version);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceGetName([Out]StringBuilder b,int count,int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceGetAttribute(out int value,int attr,int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDevicePrimaryCtxRetain(out IntPtr ctx,int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDevicePrimaryCtxRelease_v2(int d);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuCtxPushCurrent_v2(IntPtr ctx);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuCtxPopCurrent_v2(out IntPtr old);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuModuleLoadData(out IntPtr module,[In]byte[] ptx);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuModuleGetFunction(out IntPtr f, IntPtr module,[MarshalAs(UnmanagedType.LPStr)] string name);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuModuleUnload(IntPtr module);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuMemAlloc_v2(out ulong ptr, UIntPtr bytes);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuMemsetD32_v2(ulong ptr,uint value,UIntPtr words);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuMemFree_v2(ulong ptr);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuMemcpyDtoH_v2(IntPtr target, ulong source, UIntPtr bytes);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuLaunchKernel(IntPtr f,uint gx,uint gy,uint gz,uint bx,uint by,uint bz,
        uint shared,IntPtr stream,[In] IntPtr[] args,IntPtr extra);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuCtxSynchronize();
    [DllImport(Lib,ExactSpelling=true)] static extern int cuGetErrorName(int error,out IntPtr text);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuGetErrorString(int error,out IntPtr text);
    const string ProgramText=@"
.version 7.8
.target sm_89
.address_size 64

.visible .entry sample_sm(
    .param .u64 output_ptr,
    .param .u32 salt_value
)
{
    .reg .pred %p;
    .reg .b32 %r<16>;
    .reg .b64 %rd<5>;
    .reg .f32 %f<4>;
    ld.param.u64 %rd0, [output_ptr];
    ld.param.u32 %r0, [salt_value];
    mov.u32 %r1, %ctaid.x;
    mov.u32 %r2, %ntid.x;
    mov.u32 %r3, %tid.x;
    mad.lo.u32 %r4, %r1, %r2, %r3;
    mul.wide.u32 %rd1, %r4, 16;
    cvta.to.global.u64 %rd2, %rd0;
    add.u64 %rd3, %rd2, %rd1;
    mov.u32 %r5, %smid;
    xor.b32 %r6, %r4, %r0;
    and.b32 %r7, %r6, 255;
    cvt.rn.f32.u32 %f0, %r7;
    mov.u32 %r8, 1;
L_CALC:
    mad.lo.u32 %r6, %r6, 1664525, 1013904223;
    xor.b32 %r6, %r6, %r8;
    and.b32 %r9, %r6, 63;
    cvt.rn.f32.u32 %f1, %r9;
    cvt.rn.f32.u32 %f2, %r8;
    fma.rn.f32 %f0, %f1, %f2, %f0;
    add.u32 %r8, %r8, 1;
    setp.le.u32 %p, %r8, 32;
    @%p bra L_CALC;
    mov.b32 %r10, %f0;
    mov.u32 %r11, %smid;
    st.global.v4.u32 [%rd3], {%r5, %r11, %r6, %r10};
    ret;
}
";
    static void Check(int code,string op) {
        if(code==0) return;
        IntPtr name,desc;
        string why = cuGetErrorName(code,out name)==0 ? Marshal.PtrToStringAnsi(name) : "Código "+code;
        if(cuGetErrorString(code,out desc)==0) why+=" · "+Marshal.PtrToStringAnsi(desc);
        throw new InvalidOperationException(op+" · "+why);
    }
    static void Note(Report r, int code,string op) {
        if(code!=0) r.Cleanup+=op+" ("+code+") ";
    }
    static int Release(int d) {
        try {return cuDevicePrimaryCtxRelease_v2(d);}
        catch(EntryPointNotFoundException) {return cuDevicePrimaryCtxRelease(d);}
    }
    static Adapter Info(int index, out int device) {
        var card=new Adapter{Index=index};
        Check(cuDeviceGet(out device,index),"Acceso a GPU "+index);
        var name=new StringBuilder(256);
        var pci=new StringBuilder(64);
        Check(cuDeviceGetName(name,name.Capacity,device),"Modelo de GPU");
        Check(cuDeviceGetPCIBusId(pci,pci.Capacity,device),"Bus PCI");
        card.Name=name.ToString();
        card.Bus=pci.ToString();
        Check(cuDriverGetVersion(out card.Api),"Versión CUDA");
        Check(cuDeviceGetAttribute(out card.Major,75,device),"Arquitectura CUDA");
        Check(cuDeviceGetAttribute(out card.Minor,76,device),"Arquitectura CUDA");
        Check(cuDeviceGetAttribute(out card.Count,16,device),"Número de SM");
        UIntPtr total;
        Check(cuDeviceTotalMem_v2(out total,device),"Memoria de GPU");
        card.Bytes=total.ToUInt64();
        return card;
    }
    public static List<Adapter> Discover(out string note) {
        Check(cuInit(0),"Inicialización de CUDA");
        int count;
        Check(cuDeviceGetCount(out count),"Detección de tarjetas");
        var cards=new List<Adapter>();
        var issues=new List<string>();
        for(int i=0;i<count;i++) {
            try {
                int device;
                Adapter a=Info(i,out device);
                if(a.CC<50 || a.Count<=0) issues.Add("GPU "+i+" sin perfil compatible");
                else cards.Add(a);
            } catch(Exception e) {issues.Add("GPU "+i+" · "+e.Message);}
        }
        note=String.Join("  /  ",issues.ToArray());
        if(cards.Count==0) throw new InvalidOperationException(note==""?"El controlador no expone ninguna GPU compatible.":note);
        return cards;
    }
    static string BuildPtx(Adapter a) {
        string[] pair=a.Ptx.Split('|');
        return ProgramText.Replace(".version 7.8",".version "+pair[0]).Replace(".target sm_89",".target sm_"+pair[1]);
    }
    public static void Run(Report r,Action<string> progress,Func<bool> cancel) {
        int device;
        Check(cuInit(0),"Inicialización de CUDA");
        Adapter actual=Info(r.Card.Index,out device);
        if(actual.Name!=r.Card.Name || actual.CC!=r.Card.CC || actual.Bus!=r.Card.Bus || actual.Count!=r.Card.Count)
            throw new InvalidOperationException("La lista de GPU ha cambiado. Cierra y vuelve a abrir la aplicación.");
        r.Declared=actual.Count;
        progress("Preparando cálculos INT32 y FP32 en la GPU "+r.Card.Index);
        var buffer = new uint[Report.N*4];
        var bytes = new UIntPtr((uint)(buffer.Length * 4));
        IntPtr ctx=IntPtr.Zero,mod=IntPtr.Zero,fn=IntPtr.Zero;
        bool retained=false, pushed=false, loaded=false, allocated=false;
        ulong memory=0;
        var pin = default(GCHandle);
        IntPtr arg = IntPtr.Zero;
        try {
            Check(cuDevicePrimaryCtxRetain(out ctx,device),"Contexto de CUDA");
            retained=true;
            Check(cuCtxPushCurrent_v2(ctx),"Activación del contexto");
            pushed=true;
            Check(cuModuleLoadData(out mod,Encoding.ASCII.GetBytes(BuildPtx(r.Card)+"\0")),"Compilación PTX");
            loaded=true;
            Check(cuModuleGetFunction(out fn,mod,"sample_sm"),"Selección del cálculo");
            Check(cuMemAlloc_v2(out memory,bytes),"Reserva de 4 MiB de VRAM");
            allocated=true;
            pin=GCHandle.Alloc(buffer,GCHandleType.Pinned);
            arg=Marshal.AllocHGlobal(16);
            Marshal.WriteInt64(arg,unchecked((long)memory));
            IntPtr[] args=new IntPtr[]{arg,IntPtr.Add(arg,8)};
            for(int p=0; p<r.Passes; p++) {
                if(cancel()) {r.Problem="Prueba detenida por el usuario."; break;}
                uint salt=unchecked(0x9E3779B9u*(uint)(p+1));
                Marshal.WriteInt32(arg,8,unchecked((int)salt));
                Check(cuMemsetD32_v2(memory,uint.MaxValue,new UIntPtr((uint)buffer.Length)),"Preparación del búfer");
                Check(cuLaunchKernel(fn,Report.Blocks,1,1,Report.Lanes,1,1,0,IntPtr.Zero,args,IntPtr.Zero),"Cálculo CUDA");
                Check(cuCtxSynchronize(),"Espera del cálculo");
                Check(cuMemcpyDtoH_v2(pin.AddrOfPinnedObject(),memory,bytes),"Lectura de los resultados");
                r.Process(buffer,salt,p);
                progress("Ronda "+(p+1)+" de "+r.Passes+"   ·   "+r.Checked.ToString("N0")+" hilos contrastados con la CPU");
                if(r.Errors>0 || r.Invalid>0) break;
            }
        } finally {
            if(arg!=IntPtr.Zero) Marshal.FreeHGlobal(arg);
            if(pin.IsAllocated) pin.Free();
            if(allocated) Note(r,cuMemFree_v2(memory),"VRAM");
            if(loaded) Note(r,cuModuleUnload(mod),"Módulo");
            if(pushed) {IntPtr old; Note(r,cuCtxPopCurrent_v2(out old),"Contexto");}
            if(retained) Note(r,Release(device),"Contexto primario");
        }
    }
}
}

