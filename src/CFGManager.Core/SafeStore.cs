using System.Security.Cryptography;
using System.Text;

namespace CFGManager.Core;

public sealed record WritePlan(ConfigFile File,byte[] Content);
public sealed record Snapshot(string Location, DateTime Date, ConfigFile File);

public sealed class SafeStore(string root, Func<bool> busy)
{
    private static string Digest(byte[] data)=>Convert.ToHexString(SHA256.HashData(data));
    private string Folder(ConfigFile f)=>Path.Combine(root,Digest(Encoding.UTF8.GetBytes(f.Path.ToUpperInvariant())));
    public IEnumerable<Snapshot> History(ConfigFile f)
    {
        string dir=Folder(f);
        if(!Directory.Exists(dir))yield break;
        foreach(string path in Directory.GetFiles(dir,"*.backup").OrderDescending())
            yield return new(path,File.GetLastWriteTime(path),f);
    }

    public WritePlan Restore(Snapshot item)
    {
        if(!string.Equals(Path.GetDirectoryName(item.Location),Folder(item.File),StringComparison.OrdinalIgnoreCase)
            || new FileInfo(item.Location).Length>2_000_000) throw new IOException("无效的备份位置。");
        var bytes=File.ReadAllBytes(item.Location);
        if(!item.Location.EndsWith("-"+Digest(bytes)+".backup",StringComparison.Ordinal))
            throw new IOException("备份校验失败，已停止还原。");
        return new(item.File,bytes);
    }

    public void Backup(ConfigFile f)
    {
        var data=f.Original.ToBytes();
        var dir=Folder(f);
        Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,$"{DateTime.UtcNow:yyyyMMddHHmmssfffffff}-{Guid.NewGuid():N}-{Digest(data)}.backup");
        Persist(path,data);
        if(!File.ReadAllBytes(path).SequenceEqual(data)) throw new IOException("备份校验失败。");
    }

    private static void Persist(string path,byte[] data)
    {
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        stream.Write(data);stream.Flush(true);
    }

    private void Verify(ConfigFile file,byte[] before)
    {
        if(busy()) throw new IOException("请先退出 CS2、完美及 5E 客户端，等待 Steam 云同步完成，再试一次。");
        if(!file.CanWrite || (File.GetAttributes(file.Path)&(FileAttributes.ReadOnly|FileAttributes.ReparsePoint))!=0)
            throw new IOException("目标受保护或只读，请先检查文件。");
        if(new FileInfo(file.Path).Length!=before.Length || !File.ReadAllBytes(file.Path).SequenceEqual(before))
            throw new IOException("文件已被其他程序更改，请重新扫描后再编辑。");
    }

    private static void Replace(string path,byte[] expected,byte[] data)
    {
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        var prev=temp+".previous";
        try
        {
            Persist(temp,data);
            File.Replace(temp,path,prev);
            if(!File.ReadAllBytes(prev).SequenceEqual(expected) || !File.ReadAllBytes(path).SequenceEqual(data))
            {
                if(File.ReadAllBytes(path).SequenceEqual(data))File.Replace(prev,path,null);
                else throw new IOException("保存期间目标发生变化，上一个版本已保留在 "+prev);
                throw new IOException("文件在保存期间发生变化，已撤销本次替换。");
            }
            try{File.Delete(prev);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }

    public void Commit(IEnumerable<WritePlan> plans)
    {
        var batch=plans.ToArray();
        if(batch.Select(p=>p.File.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=batch.Length)
            throw new InvalidOperationException("存在重复文件。");
        foreach(var p in batch)
        {
            Verify(p.File,p.File.Original.ToBytes());
            if(!ConfigDocument.Parse(p.Content,p.File.Original.Format).CanEdit)
                throw new InvalidDataException("修改后无法通过语法检查。");
        }
        foreach(var p in batch)Backup(p.File);
        var done=new Stack<WritePlan>();
        try
        {
            foreach(var p in batch)
            {
                var before=p.File.Original.ToBytes();
                Verify(p.File,before);
                Replace(p.File.Path,before,p.Content);
                done.Push(p);
            }
        }
        catch(Exception error)
        {
            var failed=false;
            foreach(var p in done)
            {
                try
                {
                    if(!File.ReadAllBytes(p.File.Path).SequenceEqual(p.Content)) {failed=true;continue;}
                    Replace(p.File.Path,p.Content,p.File.Original.ToBytes());
                }
                catch{failed=true;}
            }
            if(failed)throw new IOException("部分文件无法自动回滚，请到备份页检查后还原。",error);
            throw;
        }
    }
}
