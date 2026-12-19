using System;

namespace LingguanInk;

internal enum V12HomeStorageNotice { Normal, RecoveredBackup, RecoveredPrimary, Unreadable, ReadOnly, RecoveredBackupReadOnly }

internal sealed partial class V12HomeLayer
{
    internal event Action? RecheckStorageRequested;
    private V12HomeStorageNotice _storageNotice;
    private bool StorageBlocked => _storageNotice is V12HomeStorageNotice.Unreadable or
        V12HomeStorageNotice.ReadOnly or V12HomeStorageNotice.RecoveredBackupReadOnly;

    internal static V12HomeStorageNotice NoticeFor(V12MetaStore store)
    {
        if(!store.Readable)return V12HomeStorageNotice.Unreadable;
        bool fromBackup=store.LastWarning.StartsWith("从备份恢复",StringComparison.Ordinal);
        return (fromBackup,store.WriteProtected) switch
        {
            (true,true)=>V12HomeStorageNotice.RecoveredBackupReadOnly,
            (true,false)=>V12HomeStorageNotice.RecoveredBackup,
            (false,true)=>V12HomeStorageNotice.ReadOnly,
            _=>store.LastWarning.StartsWith("从主档恢复",StringComparison.Ordinal)
                ? V12HomeStorageNotice.RecoveredPrimary : V12HomeStorageNotice.Normal
        };
    }

    private string StorageCopy() => _storageNotice switch
    {
        V12HomeStorageNotice.RecoveredBackup => _resume
            ? "已从备份恢复历练存档，可继续原局。"
            : "已从备份恢复个人进度，可下山或在洞府修行。",
        V12HomeStorageNotice.RecoveredPrimary => _resume
            ? "已从主档恢复安全点；备份不可用，仍可继续原局。"
            : "已从主档恢复个人进度；备份不可用，原档保留。",
        V12HomeStorageNotice.Unreadable => _store?.LastError.Contains("不能降级",StringComparison.Ordinal)==true
            ? "存档来自较新版本，原档保留。请使用支持此档的版本。"
            : "存档暂不可读取，原档保留。请恢复可用存档后重新检查。",
        V12HomeStorageNotice.ReadOnly or V12HomeStorageNotice.RecoveredBackupReadOnly => _resume
            ? "已读取安全点；存档只读。修复读写权限或更换不可读副本后重新检查，方可继续。"
            : "已读取个人进度；存档只读。修复读写权限或更换不可读副本后重新检查。",
        _ => ""
    };

    private void ShowDepartureAction()
    {
        _departButton.Text=StorageBlocked?"R　重新检查存档":_resume?
            (RestartFirstTide?"R　重回首潮":"R　续上次安全点"):
            _store?.Profile.LastStarter.HasValue==true?"R　沿用再战":"R　下山选式";
    }

    private void RequestStorageRecheck()
    {
        if(!Active || _busy || !StorageBlocked)return;
        if(RecheckStorageRequested==null){Tell("未能重新检查存档。原档未改变。");return;}
        _busy=true;
        RecheckStorageRequested.Invoke();
        if(Active)_busy=false;
    }
}
