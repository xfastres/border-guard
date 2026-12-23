using System;
using System.Linq;
using Godot;

namespace LingguanInk.NodeGame;

public partial class ArenaGame
{
    // Called only by --arena-smoke, using scratch records and the real scene pools.
    private void CheckArenaRegressions()
    {
        static void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        var vignette = _hud.GetNode<TextureRect>("Vignette").Texture;
        Check(vignette is GradientTexture2D gradient && gradient.Gradient.Sample(0f).A < 0.01f,
            "The HUD must leave the centre of the battlefield transparent");

        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        ClearAllPools();
        var origin = new Vector2(400, 0);
        var lantern = SpawnSingleEnemy(origin, EnemyArchetype.LanternBomber)!;
        var soldier = SpawnSingleEnemy(origin + Vector2.Right * 60f, EnemyArchetype.BladeSoldier)!;
        HandleEnemyAttack(lantern, EnemyAttackKind.BomberDetonate, Vector2.Left, origin, 124f);
        Check(!soldier.Active && _record.Insights.Contains("lantern"), "Lantern exploded outside the court");

        ClearAllPools();
        for (int i = 0; i < OrbPoolSize; i++) SpawnOrb(origin, Vector2.Zero, 1f, false, i == 0);
        _orbs[0].Age = 50f;
        _orbs[1].Age = 40f;
        _orbs[1].Magnetized = true;
        _orbs[2].Age = 30f;
        SpawnOrb(Vector2.Zero, Vector2.Zero, 5f, false, false);
        Check(_orbs[0].IsHeal && _orbs[1].Magnetized && _orbs[2].Value == 5f, "Drop pool evicted the wrong orb");
        UpdateOrbs(1f / 60);
        Check(_xp == 5f, "New XP could not be picked up from a full pool");

        StartPilotRun(SwordStyle.Cleaver, 3, 0);
        ClearAllPools();
        SpawnElites();
        var elites = _enemies.Where(e => e.Active && !e.IsMinion).ToArray();
        Check(elites.Length == 2, "Missing second elite");
        KillEnemy(elites[0], false, false, Colors.White);
        Check(!_choosingFusion, "Awarded a keystone before defeating both elites");
        KillEnemy(elites[1], false, false, Colors.White);
        Check(_choosingFusion && _orbs.Where(o => o.Active && !o.IsHeal).Sum(o => o.Value) == 80f,
            "Twin elite reward changed");
        int runs = _record.Runs;
        FinishRun(false);
        FinishRun(true);
        OpenRegularUpgrade();
        Check(_record.Runs == runs + 1 && !_victory && _modal.IsSummaryMode && !_choosingUpgrade && !_choosingFusion,
            "A second terminal event or upgrade overwrote the result");

        StartPilotRun(SwordStyle.Cleaver, 0, 0);
        Check(_enemies[0].EnemyId == 1 && !_finished && !_modal.Visible, "Restart retained the previous run");
        var boss = SpawnSingleEnemy(Vector2.Down * 165f, EnemyArchetype.Boss)!;
        DoSkillE();
        float hp = boss.Hp;
        boss.ApplyHit(100f, Vector2.Zero, 0f, Colors.White, 0f, out _);
        Check(boss.ExposedTimer == 2.5f && Mathf.IsEqualApprox(hp - boss.Hp, 130f), "E exposure changed");
        GD.Print("ARENA REGRESSION PASS vignette lantern orbs elites summary restart exposure");
    }
}
