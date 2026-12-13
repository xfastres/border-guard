using Godot;

[GlobalClass]
public partial class Wave : Resource
{
    [Export] public string Title { get; set; } = "残关";
    [Export] public int Soldiers { get; set; } = 10;
    [Export] public int Wolves { get; set; }
    [Export] public int Mages { get; set; }
    [Export] public bool General { get; set; }
    [Export] public float SpawnInterval { get; set; } = 1.5f;
    [Export] public int Income { get; set; } = 80;
}
