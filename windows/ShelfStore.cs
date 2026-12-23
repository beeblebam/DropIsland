using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Collections.Generic;

// One immutable intent per file. Only a committed file in data/ is a live card.
// Never replay a delete on restart: an interrupted operation may leave two copies.
sealed class ShelfFile {
    public string Folder,Original;
    public string Name { get{return Path.GetFileName(Original);} }
    public string Stored { get{return Path.Combine(Folder,"data",Name);} }
    public long Size;
    public bool Interrupted;
    const int UnsafeFlags=0x400|0x1000|0x40000|0x400000|0x4000; // reparse, offline, recall, EFS
    public static bool Local(string path,bool directory=false){
        try{
            if(string.IsNullOrEmpty(path)||path.Length<3||path[1]!=':'||path[2]!='\\'||path.IndexOf(':',2)>=0||
               path!=Path.GetFullPath(path)||new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return false;
            foreach(string env in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"}){
                string cloud=Environment.GetEnvironmentVariable(env);
                if(!string.IsNullOrEmpty(cloud)&&Under(path,cloud))return false;
            }
            for(string p=path;p!=null;p=Path.GetDirectoryName(p)){
                var attrs=File.GetAttributes(p);
                if(((int)attrs&UnsafeFlags)!=0||((attrs&FileAttributes.Directory)!=0)!=(p!=path||directory))return false;
            }
            return true;
        }catch(Exception){return false;}
    }
    public static bool Under(string path,string parent){
        return path.StartsWith(parent.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)
            ||string.Equals(path,parent,StringComparison.OrdinalIgnoreCase);
    }
    static void Journal(string path,params string[] lines){
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)){
            byte[] data=Encoding.UTF8.GetBytes(string.Join("\n",lines));
            file.Write(data,0,data.Length);file.Flush(true);
        }
    }
    public static List<ShelfFile> Read(string root,out bool warning,out string recovery){
        recovery=null;
        warning=false;
        var items=new List<ShelfFile>();
        if(!Directory.Exists(root))return items;
        if(!Local(root,true))throw new IOException(root);
        foreach(string dir in Directory.GetDirectories(root)){
            try{
                if(!Local(dir,true)||!Local(Path.Combine(dir,"origin.txt")))throw new IOException(dir);
                string[] info=File.ReadAllLines(Path.Combine(dir,"origin.txt"));
                string path=info[0];
                if(info.Length<3||path.Length<4||path[1]!=':'||path[2]!='\\'||Path.GetFullPath(path)!=path||
                   path.IndexOf(':',2)>=0||Under(path,root))throw new IOException(path);
                var item=new ShelfFile{Folder=dir,Original=path};
                var pending=Directory.GetFiles(dir,"pending-*");
                foreach(var record in pending){
                    if(!Local(record))throw new IOException(record);
                    string[] lines=File.ReadAllLines(record);
                    if(lines.Length!=3||!(lines[0]==item.Stored||lines[1]==item.Stored))throw new IOException(record);
                    // An interrupted rename may have completed. Never delete or overwrite either
                    // side on startup. Show the exact paths so the owner can reconcile them.
                    warning=true;
                    if(recovery==null)recovery=string.Join(Environment.NewLine,lines);
                }
                if(!File.Exists(item.Stored)){
                    string data=Path.Combine(dir,"data");
                    if(Directory.Exists(data)&&(!Local(data,true)||Directory.GetFileSystemEntries(data).Length>0))warning=true;
                    continue;
                }
                if(!Local(item.Stored))throw new IOException(dir);
                item.Size=new FileInfo(item.Stored).Length;
                item.Interrupted=pending.Length>0;
                items.Add(item);
            }catch(Exception){warning=true;}
        }
        return items.OrderByDescending(x=>Directory.GetCreationTimeUtc(x.Folder)).ToList();
    }
    public static ShelfFile Take(string root,string source,Action<int> progress,CancellationToken cancel){
        if(!Local(source)||Under(source,root))throw new IOException(source);
        Directory.CreateDirectory(root);
        if(!Local(root,true))throw new IOException(root);
        var file=new FileInfo(source);
        var item=new ShelfFile{Folder=Path.Combine(root,Guid.NewGuid().ToString("N")),Original=source,Size=file.Length};
        Directory.CreateDirectory(Path.GetDirectoryName(item.Stored));
        Journal(Path.Combine(item.Folder,"origin.txt"),source,file.Length.ToString(),file.LastWriteTimeUtc.Ticks.ToString());
        item.Transfer(source,item.Stored,progress,cancel);
        return item;
    }
    public void Restore(string target,Action<int> progress,CancellationToken cancel){
        if(Path.GetFileName(target)!=Name||Under(target,Path.GetDirectoryName(Folder)))throw new IOException(target);
        Transfer(Stored,target,progress,cancel);
        ForgetIfMoved();
    }
    // Never delete a payload. Remove the journal only when the data directory is genuinely empty.
    public void ForgetIfMoved(){
        try{
            if(!Local(Folder,true)||!Local(Path.GetDirectoryName(Stored),true))return;
            if(Directory.GetFiles(Folder,"pending-*").Length!=0)return;
            Directory.Delete(Path.GetDirectoryName(Stored),false);
            File.Delete(Path.Combine(Folder,"origin.txt"));
            Directory.Delete(Folder,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileEx(string from,string to,int flags);
    delegate int CopyProgress(long total,long copied,long size,long done,uint number,uint reason,IntPtr from,IntPtr to,IntPtr context);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool CopyFileEx(string from,string to,CopyProgress callback,IntPtr context,IntPtr cancel,uint flags);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,int disposition,int flags,IntPtr template);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle file,int kind,byte[] buffer,int length);
    static FileStream LockFile(string path,bool write){
        var handle=CreateFile(path,0x80010000u|(write?0x40000000u:0),1,IntPtr.Zero,3,0x00200000,IntPtr.Zero);
        if(handle.IsInvalid)throw new Win32Exception();
        return new FileStream(handle,write?FileAccess.ReadWrite:FileAccess.Read);
    }
    static void RenameLocked(FileStream stream,string target){
        byte[] name=Encoding.Unicode.GetBytes(target);
        int offset=IntPtr.Size*2;
        byte[] buffer=new byte[offset+4+name.Length+2];
        BitConverter.GetBytes(name.Length).CopyTo(buffer,offset);name.CopyTo(buffer,offset+4);
        if(!SetFileInformationByHandle(stream.SafeFileHandle,3,buffer,buffer.Length))throw new Win32Exception();
    }
    void Transfer(string source,string target,Action<int> progress,CancellationToken cancel){
        string parent=Path.GetDirectoryName(target);
        if(!Local(source)||!Local(parent,true)||File.Exists(target)||Directory.Exists(target))throw new IOException(target);
        cancel.ThrowIfCancellationRequested();
        if(MoveFileEx(source,target,8))return; // WRITE_THROUGH, no replace and no copy fallback
        int code=Marshal.GetLastWin32Error();
        if(code!=17)throw new Win32Exception(code);
        if(new DriveInfo(Path.GetPathRoot(target)).DriveFormat!="NTFS")throw new NotSupportedException("NTFS: "+parent);
        string id=Guid.NewGuid().ToString("N");
        string temp=Path.Combine(parent,".DropIsland-"+id+".part");
        string pending=Path.Combine(Folder,"pending-"+id);
        Journal(pending,source,target,temp);
        int last=-1;
        CopyProgress callback=(length,done,a,b,c,d,e,f,g)=>{
            int pct=(int)(done*50.0/Math.Max(1,length));
            if(pct!=last){last=pct;progress(pct);}
            return cancel.IsCancellationRequested?1:0;
        };
        if(!CopyFileEx(source,temp,callback,IntPtr.Zero,IntPtr.Zero,1)){
            int error=Marshal.GetLastWin32Error();
            if(!File.Exists(temp)&&File.Exists(source))File.Delete(pending);
            cancel.ThrowIfCancellationRequested();throw new Win32Exception(error);
        }
        // Verify every byte under exclusive write/delete locks. Publish the exact checked handle,
        // then mark the exact checked source for deletion, never a later file at the same path.
        using(var output=LockFile(temp,true))
        using(var input=LockFile(source,false)){
            output.Flush(true);
            if(input.Length!=output.Length)throw new IOException(temp);
            var x=new byte[262144];var y=new byte[x.Length];
            while(input.Position<input.Length){
                cancel.ThrowIfCancellationRequested();
                int n=input.Read(x,0,x.Length);
                if(n==0||output.Read(y,0,n)!=n)throw new IOException(temp);
                for(int i=0;i<n;i++)if(x[i]!=y[i])throw new IOException(temp);
                int pct=50+(int)(input.Position*49.0/input.Length);
                if(pct!=last){last=pct;progress(pct);}
            }
            cancel.ThrowIfCancellationRequested();
            RenameLocked(output,target);
            output.Flush(true);
            if(!SetFileInformationByHandle(input.SafeFileHandle,4,new byte[]{1},1))throw new Win32Exception();
        }
        File.Delete(pending);progress(100);
    }
}
