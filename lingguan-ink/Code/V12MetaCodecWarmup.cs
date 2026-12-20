using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace LingguanInk;

public sealed partial class V12MetaStore
{
    private static readonly Lazy<Task> CheckpointCodecs = new(() => Task.Run(PrimeCheckpointCodecs));

    // Only in-memory DTOs: never inspect a profile, open a filesystem entry, make a
    // receipt, enter Godot, or move a durable write off the foreground transaction.
    internal static Task V12WarmCheckpointCodecsAsync() => CheckpointCodecs.Value;

    private static void PrimeCheckpointCodecs()
    {
        try
        {
            var growth=new V12GrowthState(1,1,2,0,0,0,0,0,[],[],new V12GrowthOffer(1,[1,2,3],false,false));
            var book=new V12BuildSnapshot(1,new int[InkCards.RewardCount],
                Enumerable.Range(0,InkCards.SlotCount).Select(_=>Array.Empty<int>()).ToArray(),-1,[0,0,0],0);
            var hero=new V12HeroSave(0,0,1,0,100,120,0,1,0,1,1,1,1);
            var tide=new V12TideSnapshot(1,1,40,40,0,1200,1200,false,40,40,41);
            string sample=JsonSerializer.Serialize(new V12SafeSave(1,1200,1800,20,hero,book,growth,tide,false));
            _=JsonSerializer.Deserialize<V12SafeSave>(sample);
            _=StateShape(sample);
            var demo=new V12MetaArchive { Active=new(Guid.Empty,1,SwordSchool.Thunder,1,0,sample,V12MetaEvidence.Empty) };
            using var document=JsonDocument.Parse(JsonSerializer.SerializeToUtf8Bytes(demo,Json));
            _=document.RootElement.Deserialize<V12MetaArchive>(Json);
        }
        catch(Exception ex) when(ex is JsonException or NotSupportedException)
        {
            // A primer is optional. Actual saves still fail/present errors under the normal transaction.
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }
}
