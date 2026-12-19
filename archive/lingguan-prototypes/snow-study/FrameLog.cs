using Godot;
using System.Globalization;
using System.Text;

internal sealed class FrameLog
{
    readonly StringBuilder rows=new("frame,interval_us,engine_delta_us,update_us,hero,enemy,over_16667us\n");
    readonly string path="user://snow-"+System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff",CultureInfo.InvariantCulture)+".csv";
    ulong previous;
    int frame;
    public void Sample(ulong start,double delta,Act hero,Act enemy)
    {
        ulong elapsed=Time.GetTicksUsec()-start;
        ulong interval=previous==0?0:start-previous;
        previous=start;
        rows.Append(++frame).Append(',').Append(interval).Append(',').Append((long)(delta*1000000))
            .Append(',').Append(elapsed).Append(',').Append(hero).Append(',').Append(enemy)
            .Append(',').AppendLine(interval>16667?"1":"0");
        if(frame%600==0)Flush();
    }
    public void Flush()
    {
        if(rows.Length==0)return;
        using var file=Godot.FileAccess.Open(path,Godot.FileAccess.FileExists(path)?
            Godot.FileAccess.ModeFlags.ReadWrite:Godot.FileAccess.ModeFlags.Write);
        if(file==null){ GD.PushWarning("Frame log unavailable"); rows.Clear(); return; }
        file.SeekEnd();
        file.StoreString(rows.ToString());
        rows.Clear();
    }
}
