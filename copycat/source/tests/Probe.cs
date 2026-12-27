using System.Diagnostics;
static class Probe{
    public static void Run(string r){
        string input=Path.Combine(r,"bench.dat"),output=Path.Combine(r,"test.dat");
        byte[] block=new byte[1<<20];using(var f=File.Create(input)){
            for(int i=0;i<512;i++){Random.Shared.NextBytes(block);f.Write(block);}
        }
        for(int repeat=0;repeat<5;repeat++){
            int[] choices=[0,1,2,4,8];
            foreach(int k in choices.Skip(repeat).Concat(choices.Take(repeat))){
                var sw=Stopwatch.StartNew();
                if(k==0)File.Copy(input,output);
                else{
                    using var a=File.OpenHandle(input,FileMode.Open,FileAccess.Read,FileShare.Read,FileOptions.Asynchronous);
                    using var b=File.OpenHandle(output,FileMode.CreateNew,FileAccess.Write,FileShare.None,FileOptions.Asynchronous,512L<<20);
                    RandomAccess.SetLength(b,512L<<20);
                    Parallel.For(0,k,i=>{
                        var buf=System.Buffers.ArrayPool<byte>.Shared.Rent(2<<20);
                        for(int j=i;j<256;j+=k){
                            long off=j*2097152L;
                            if(RandomAccess.Read(a,buf.AsSpan(0,2097152),off)!=2097152)throw new IOException();
                            RandomAccess.Write(b,buf.AsSpan(0,2097152),off);
                        }
                        System.Buffers.ArrayPool<byte>.Shared.Return(buf);
                    });
                }
                Console.WriteLine($"large {k} {sw.ElapsedMilliseconds}");File.Delete(output);
            }
            Thread.Sleep(800);
        }
        var src=Directory.CreateDirectory(Path.Combine(r,"data")).FullName;
        Parallel.For(0,1500,i=>File.WriteAllBytes(Path.Combine(src,i+".dat"),block[..8192]));
        var files=Directory.GetFiles(src);
        for(int repeat=0;repeat<2;repeat++){
            int[] choices=[4,8,12,16,24];
            foreach(int k in repeat==1?choices.Reverse():choices){
                var dest=Directory.CreateDirectory(Path.Combine(r,"dst")).FullName;
                var sw=Stopwatch.StartNew();Parallel.ForEach(files,new ParallelOptions{MaxDegreeOfParallelism=k},f=>File.Copy(f,Path.Combine(dest,Path.GetFileName(f))));
                Console.WriteLine($"small {k} {sw.ElapsedMilliseconds}");Directory.Delete(dest,true);
            }
        }
    }
}
