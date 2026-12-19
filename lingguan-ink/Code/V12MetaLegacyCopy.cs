using System;
using System.IO;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    internal const string LegacyImportCopyFile = "legacy-import/lingguan-ink-profile.json";

    // Deliberately no Godot user:// lookup and no scan or path picker. Only a copied
    // old water-ink journal under this candidate's own folder may be opted into.
    internal bool ImportLegacyCopy()
    {
        if (!Reload() || WriteProtected) return Reject("候选存档不可写，未读取旧履历副本");
        if (Active!=null || Profile.LegacyImported || Profile.Runs!=0 || Profile.BankedWaves!=0)
            return Reject("只能向空白候选档导入一次旧履历");
        try
        {
            var copy = Path.Combine(directory,LegacyImportCopyFile);
            var sourceDir = Path.GetDirectoryName(copy)!;
            if ((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(sourceDir)&FileAttributes.ReparsePoint)!=0 ||
                (File.GetAttributes(copy)&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=0)
                return Reject("只接受候选目录内的普通副本，不跟随链接");
            // A genuine regular backup may be used for recovery when the explicit copied
            // primary is damaged. Reject aliases rather than pointing at real journals.
            var backup=new FileInfo(copy+".bak");
            if(backup.LinkTarget!=null || (backup.Exists && (backup.Attributes&FileAttributes.ReparsePoint)!=0))
                return Reject("副本备份不是普通文件，不导入");
            return ImportLegacy(new InkMetaStore(sourceDir));
        }
        catch(Exception e) when(StorageFault(e))
        { return Reject("没有可读的旧水墨履历副本："+LegacyImportCopyFile); }
    }
}
