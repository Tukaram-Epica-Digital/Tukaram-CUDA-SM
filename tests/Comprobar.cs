using System;
using System.IO;
using System.Reflection;
namespace SmLab {
class QA {
    static void Check(bool ok,string title) {
        if(!ok) throw new Exception("FALLO "+title);
        Console.WriteLine("OK "+title);
    }
    static void Vector(uint i, uint p, uint word, uint sum,uint raw) {
        uint a,b; Report.Expected(i,unchecked(0x9E3779B9u*(p+1)),out a,out b);
        Check(a==word&&b==sum&&FloatWord.Raw(b)==raw,"int32/fp32 "+i);
    }
    public static int Main() {
        try { Test(); return 0; } catch(Exception e) { Console.WriteLine(e); return 1;}
    }
    static void Test() {
        Vector(0,0,2838677849u,14289,1180648448);
        Vector(31,1,2331507021u,13509,1179849728);
        Vector(81999,2,679800932,16988,1183102976);
        Vector(262143,3,1040026299,19187,1184228864);
        var data=new uint[Report.N*4];
        Report[] cases = new Report[15];
        int[] counts = new int[] {76,78,80,74,76,76,76,78,76,1,16,84,128,170,256};
        for(int i=0;i<cases.Length;i++) cases[i]=new Report{Card=new Adapter{Index=i,Name="Simulada",Bus="0000:01:00.0",Major=8,Minor=9,Api=13050,Count=counts[i],Bytes=16000UL<<20},Declared=(i<3||i>=9?counts[i]:76)};
        for(int pass=0;pass<cases[0].Passes;pass++) {
            uint salt=unchecked((uint)(pass+1)*0x9E3779B9u);
            for(int i=0;i<Report.N;i++){
                uint w,s; Report.Expected((uint)i,salt,out w,out s);
                data[i*4+2]=w;
                data[i*4+3]=FloatWord.Raw(s);
            }
            for(int k=0;k<cases.Length;k++) {
                for(int i=0;i<Report.N;i++) {
                    uint id=(uint)((i/32)%counts[k]);
                    if(id>=4) id+=3;
                    data[i*4]=data[i*4+1]=id;
                }
                if(k==4&&pass==3) data[3]^=1;
                if(k==5) data[1]=5;
                if(k==6) data[0]=uint.MaxValue;
                if(k==8 && pass==2) data[2]^=1;
                cases[k].Process(data,salt,pass);
                if(k==4&&pass==3) data[3]^=1;
                if(k==8&&pass==2) data[2]^=1;
                if(pass==1) Check(cases[k].Verified==0,"minimo 3 rondas "+k);
            }
        }
        for(int i=0;i<3;i++)Check(cases[i].Complete&&cases[i].Verified==counts[i]&&cases[i].Checked==3145728,"identificadores dispersos "+counts[i]);
        Check(!cases[3].Complete&&cases[3].Verified==74,"faltan SM");
        Check(!cases[4].Complete&&cases[4].Verified==75&&cases[4].Errors==1,"FP32 bit alterado");
        Check(cases[5].Complete&&cases[5].Changed==cases[0].Passes,"descarta migraciones");
        Check(!cases[6].Complete&&cases[6].Invalid==cases[0].Passes,"centinela sin escribir");
        Check(!cases[7].Complete&&cases[7].Verified==78,"incoherencia de recuento");
        Check(!cases[8].Complete&&cases[8].Errors==1,"fallo de enteros");
        Check(cases[4].FloatErrors==1 && cases[4].IntErrors==0 && cases[8].IntErrors==1 && cases[8].FloatErrors==0,"separa errores INT32 / FP32");
        for(int i=9;i<cases.Length;i++) Check(cases[i].Complete&&cases[i].Verified==counts[i],"SM "+counts[i]);
        var extended=new Report{Passes=120, Declared=76};
        for(int i=0;i<Report.N;i++) data[i*4]=data[i*4+1]=(uint)((i/32)%76);
        for(int i=0;i<120;i++) extended.Process(data,unchecked(12u*0x9E3779B9u),i);
        Check(extended.Complete && extended.Checked==31457280 && extended.Verified==76,"120 rondas");
        foreach(int cc in new int[]{50,52,53,60,61,62,70,72,75,80,86,87,89,90,100,103,110,120,121}) {
            var a=new Adapter{Major=cc/10,Minor=cc%10};
            string target=a.Ptx.Split('|')[1];
            var ptx=(string)typeof(Gpu).GetMethod("BuildPtx",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{a});
            Check(a.Family!="CUDA" && Int32.Parse(target)<=cc && ptx.Contains(".target sm_"+target+"\n") && ptx.Contains(".version "+a.Ptx.Split('|')[0]+"\n"),a.Family+" "+a.Level);
        }
        try {var unknown=new Adapter{Major=3}; string v=unknown.Ptx; throw new Exception(v);} catch(NotSupportedException) {}
        string root=Path.Combine("build","qa-"+Guid.NewGuid().ToString("N"));
        cases[0].Save(root); cases[0].Save(root);cases[14].Save(root);
        var txt=Directory.GetFiles(Path.Combine(root,"Resultados"),"GPU0-*.txt");
        Check(txt.Length==2&&File.ReadAllText(txt[0])==cases[0].Summary()&&File.ReadAllText(txt[1]).Contains("COBERTURA COMPLETA"),"TXT con nombres unicos y nuevos");
        var csv=Directory.GetFiles(Path.Combine(root,"Resultados"),"GPU14-*.csv");
        Check(csv.Length==1 && File.ReadAllLines(csv[0]).Length==257 && File.ReadAllText(csv[0])==cases[14].Csv(),"CSV de 256 SM");
    }
}
}
