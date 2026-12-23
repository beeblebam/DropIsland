using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

class Setup {
    const string uninstall=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\DropIsland";
    static string T(string en,string ru){return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru"?ru:en;}
    static void Extract(string target){
        using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload"))
        using(var dest=File.Create(target))src.CopyTo(dest);
    }
    static void InstallFiles(string dir){
        Directory.CreateDirectory(dir);
        string target=Path.Combine(dir,"DropIsland.exe");
        string stage=Path.Combine(dir,Guid.NewGuid()+".tmp");
        try{
            Extract(stage);
            if(File.Exists(target))File.Replace(stage,target,null);
            else File.Move(stage,target);
        }finally{if(File.Exists(stage))File.Delete(stage);}
        File.Copy(Assembly.GetExecutingAssembly().Location,Path.Combine(dir,"Uninstall.exe"),true);
    }
    static void RemoveFiles(string dir){
        File.Delete(Path.Combine(dir,"DropIsland.exe"));
        File.Delete(Path.Combine(dir,"Uninstall.exe"));
        if(Directory.Exists(dir)&&Directory.GetFileSystemEntries(dir).Length==0)Directory.Delete(dir);
    }
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==1&&args[0]=="--test"){
                var tmp=Path.GetTempFileName();
                try{
                    Extract(tmp);
                    return System.Linq.Enumerable.SequenceEqual(File.ReadAllBytes(tmp),File.ReadAllBytes(Path.Combine(Application.StartupPath,"DropIsland.exe")))?0:1;
                }finally{File.Delete(tmp);}
            }
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","DropIsland");
            string exe=Path.Combine(dir,"DropIsland.exe"),setup=Path.Combine(dir,"Uninstall.exe");
            string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"DropIsland.lnk");
            bool remove=args.Length>0&&args[0]=="/uninstall";
            if(remove&&Application.ExecutablePath.Equals(setup,StringComparison.OrdinalIgnoreCase)){
                var tmp=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".exe");
                File.Copy(setup,tmp);Process.Start(tmp,"/uninstall");return 0;
            }
            if(MessageBox.Show(remove?T("Remove DropIsland? Settings, pins and shelf files will be kept.","Удалить DropIsland? Настройки, закреплённые записи и файлы на полке сохранятся."):
                T("Install DropIsland for this user?","Установить DropIsland для текущего пользователя?")+"\n"+dir,
                "DropIsland",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return 0;
            System.Threading.Mutex mutex;
            if(System.Threading.Mutex.TryOpenExisting(@"Local\DropIsland.WPF",out mutex)){
                mutex.Dispose();throw new IOException(T("Quit DropIsland first.","Сначала завершите DropIsland через меню островка."));
            }
            if(remove){
                RemoveFiles(dir);File.Delete(link);
                using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true))
                    if(k!=null&&(string)k.GetValue("DropIsland")=="\""+exe+"\"")k.DeleteValue("DropIsland");
                Registry.CurrentUser.DeleteSubKeyTree(uninstall,false);

            }else{
                InstallFiles(dir);
                using(var k=Registry.CurrentUser.CreateSubKey(uninstall)){
                    k.SetValue("DisplayName","DropIsland");k.SetValue("DisplayVersion","1.2.0-preview");
                    k.SetValue("DisplayIcon",exe);k.SetValue("UninstallString","\""+setup+"\" /uninstall");
                }
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut=shell.CreateShortcut(link);shortcut.TargetPath=exe;shortcut.WorkingDirectory=dir;shortcut.Save();
                Process.Start(exe);
            }
            return 0;
        }catch(Exception e){MessageBox.Show(e.Message,"DropIsland");return 1;}
    }
}
