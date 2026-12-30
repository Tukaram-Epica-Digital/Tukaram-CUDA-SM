// Tukaram Épica Digital • Verificación de SM • ASUS G634JY • v1.0.1
// Aplicación de usuario. Sin ajustes del sistema, sin servicios y sin red.
// Compilación x64 para .NET Framework 4.x. Ver LEEME.txt.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
[assembly: AssemblyTitle("CUDA · Verificación de SM para ASUS G634JY")]
[assembly: AssemblyVersion("1.0.1.0")]
namespace AsusSm {
internal static class Target {
    static string ReadField(string table, string key) {
        using (var query = new ManagementObjectSearcher("SELECT "+key+" FROM "+table))
        using (var rows = query.Get()) {
            foreach(ManagementObject obj in rows) using(obj) return Convert.ToString(obj[key]).Trim();
        }
        return "";
    }
    public static void Check(Report r) {
        if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException("Se requiere Windows x64.");
        string model = ReadField("Win32_ComputerSystem","Model");
        if (model.IndexOf("G634JY",StringComparison.OrdinalIgnoreCase)<0)
            throw new InvalidOperationException("El modelo de la placa no coincide con G634JY.");
        r.Bios = ReadField("Win32_BIOS", "SMBIOSBIOSVersion");
        int found = 0, nv = 0;
        using (var q = new ManagementObjectSearcher("SELECT PNPDeviceID, DriverVersion FROM Win32_VideoController"))
        using (var controllers = q.Get()) {
            foreach(ManagementObject o in controllers) using(o) {
                string key = Convert.ToString(o["PNPDeviceID"]).ToUpperInvariant();
                if (key.StartsWith(@"PCI\VEN_10DE&")) nv++;
                if (key.StartsWith(@"PCI\VEN_10DE&DEV_2757&SUBSYS_213D1043&")) {
                    found++;
                    r.Driver = Convert.ToString(o["DriverVersion"]);
                }
            }
        }
        if(found!=1 || nv!=1) throw new InvalidOperationException("No se pudo identificar una única GPU NVIDIA con PCI 10DE:2757 y subsistema 213D1043.");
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
    public const int Blocks = 8192, Lanes=32, N=Blocks*Lanes, Passes=12;
    public readonly SortedDictionary<uint,Row> Rows = new SortedDictionary<uint,Row>();
    public string Bios="", Driver="", Name="", Problem="", Cleanup="";
    public int Declared, Completed, Checked, Errors, Changed, Invalid, CudaVersion;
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
            if(Complete) return "Cobertura completa";
            return "Resultado parcial";
        }
    }
    public string Explain() {
        if(Problem!="") return Problem;
        if(Errors>0) return "Hay cálculos que difieren de la referencia CPU. Revisa el informe antes de sacar conclusiones.";
        if(Cleanup!="") return "CUDA avisó de un error al liberar recursos. Consulta el informe.";
        if(!Complete) return "El muestreo no permite confirmar todos los SM. Repite con las demás aplicaciones de GPU cerradas.";
        if(Declared==76) return "Los 76 SM de fábrica han superado el cálculo. Esta prueba no determina si los otros cuatro funcionan.";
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
            if(!match) Errors++;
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
        b.AppendLine("ASUS ROG STRIX SCAR 16  /  G634JY  /  CUDA SM 1.0.1");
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
        b.AppendLine("Diferencias de cálculo     "+Errors);
        b.AppendLine("Cambios de ID descartados  "+Changed);
        b.AppendLine("Identificadores inválidos  "+Invalid);
        b.AppendLine();
        b.AppendLine("GPU                 "+Name);
        if(Name!="") b.AppendLine("PCI                 10DE:2757 / 213D1043 / 01:00.0");
        b.AppendLine("BIOS                "+Bios);
        b.AppendLine("Controlador Windows "+Driver);
        if(CudaVersion!=0) b.AppendLine("API CUDA            "+(CudaVersion/1000)+"."+((CudaVersion%1000)/10));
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
        b.AppendLine("Referencia del equipo: 76 SM. Capacidad teórica del AD103 completo: 80 SM.");
        return b.ToString();
    }
    public string Save(string root) {
        string dir=Path.Combine(root,"Resultados");
        Directory.CreateDirectory(dir);
        string file=Path.Combine(dir,"SM-"+Started.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".txt");
        using(var stream=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var writer=new StreamWriter(stream,new UTF8Encoding(true))) writer.Write(Summary());
        return file;
    }
}
internal static class Gpu {
    // Solo la API CUDA oficial. Ruta fija del sistema en el ASUS.
    const string Lib=@"C:\Windows\System32\nvcuda.dll";
    [DllImport(Lib,ExactSpelling=true)] static extern int cuInit(uint flags);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDriverGetVersion(out int version);
    [DllImport(Lib,ExactSpelling=true)] static extern int cuDeviceGetByPCIBusId(out int d, [MarshalAs(UnmanagedType.LPStr)] string bus);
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
    public static void Run(Report r,Action<string> progress) {
        progress("Verificando el modelo del ASUS y el identificador PCI");
        Target.Check(r);
        progress("Consultando la RTX 4090 Laptop en el bus 01:00.0");
        Check(cuInit(0),"Inicialización de CUDA");
        Check(cuDriverGetVersion(out r.CudaVersion),"Versión CUDA");
        int device;
        Check(cuDeviceGetByPCIBusId(out device,"0000:01:00.0"),"Identificación del adaptador");
        var name = new StringBuilder(256);
        Check(cuDeviceGetName(name,name.Capacity,device),"Nombre de la GPU");
        if(name.ToString().IndexOf("RTX 4090 Laptop",StringComparison.OrdinalIgnoreCase)<0)
            throw new InvalidOperationException("La GPU CUDA en 01:00.0 no es una RTX 4090 Laptop.");
        r.Name = name.ToString();
        int major,minor;
        Check(cuDeviceGetAttribute(out major,75,device),"Arquitectura CUDA");
        Check(cuDeviceGetAttribute(out minor,76,device),"Arquitectura CUDA");
        if(major!=8 || minor!=9) throw new InvalidOperationException("Se esperaba un dispositivo Ada con capacidad CUDA 8.9.");
        Check(cuDeviceGetAttribute(out r.Declared,16,device),"Número de SM");
        if(r.Declared<1 || r.Declared>80) throw new InvalidOperationException("La cantidad de SM declarada no concuerda con AD103.");
        progress("Preparando el cálculo INT32 y FP32 en CUDA");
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
            Check(cuModuleLoadData(out mod,Encoding.ASCII.GetBytes(ProgramText+"\0")),"Compilación PTX");
            loaded=true;
            Check(cuModuleGetFunction(out fn,mod,"sample_sm"),"Selección del cálculo");
            Check(cuMemAlloc_v2(out memory,bytes),"Reserva de 4 MiB de VRAM");
            allocated=true;
            pin=GCHandle.Alloc(buffer,GCHandleType.Pinned);
            arg=Marshal.AllocHGlobal(16);
            Marshal.WriteInt64(arg,unchecked((long)memory));
            IntPtr[] args=new IntPtr[]{arg,IntPtr.Add(arg,8)};
            for(int p=0; p<Report.Passes; p++) {
                uint salt=unchecked(0x9E3779B9u*(uint)(p+1));
                Marshal.WriteInt32(arg,8,unchecked((int)salt));
                Check(cuMemsetD32_v2(memory,uint.MaxValue,new UIntPtr((uint)buffer.Length)),"Preparación del búfer");
                Check(cuLaunchKernel(fn,Report.Blocks,1,1,Report.Lanes,1,1,0,IntPtr.Zero,args,IntPtr.Zero),"Cálculo CUDA");
                Check(cuCtxSynchronize(),"Espera del cálculo");
                Check(cuMemcpyDtoH_v2(pin.AddrOfPinnedObject(),memory,bytes),"Lectura de los resultados");
                r.Process(buffer,salt,p);
                progress("Ronda "+(p+1)+" de "+Report.Passes+"   ·   "+r.Checked.ToString("N0")+" hilos contrastados con la CPU");
                if(r.Errors>0 || r.Invalid>0) break;
            }
        } finally {
            if(arg!=IntPtr.Zero) Marshal.FreeHGlobal(arg);
            if(pin.IsAllocated) pin.Free();
            if(allocated) Note(r,cuMemFree_v2(memory),"VRAM");
            if(loaded) Note(r,cuModuleUnload(mod),"Módulo");
            if(pushed) {IntPtr old; Note(r,cuCtxPopCurrent_v2(out old),"Contexto");}
            if(retained) Note(r,cuDevicePrimaryCtxRelease_v2(device),"Contexto primario");
        }
    }
}
}

