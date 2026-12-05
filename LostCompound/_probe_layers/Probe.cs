using LostCompound.Tools;

internal static class Probe
{
    private static int _pass;
    private static int _fail;

    private static void Check(string name, bool ok, string detail = "")
    {
        if (ok) { _pass++; Console.WriteLine("[PASS] " + name + (detail.Length > 0 ? "  " + detail : "")); }
        else { _fail++; Console.WriteLine("[FAIL] " + name + "  " + detail); }
    }

    private static void Main()
    {
        Console.WriteLine("=== 第 1 步：层数变量化 ===");

        // 随机区间
        bool normalRange = true, hardRange = true;
        var normalSeen = new SortedSet<int>();
        var hardSeen = new SortedSet<int>();
        for (int i = 0; i < 4000; i++)
        {
            int n = GameProgress.RollLastLayer(GameDifficulty.Normal);
            if (n < 10 || n > 12) normalRange = false;
            normalSeen.Add(n);

            int h = GameProgress.RollLastLayer(GameDifficulty.Hard);
            if (h < 7 || h > 11) hardRange = false;
            hardSeen.Add(h);
        }
        Check("普通层数落在 10-12", normalRange, "取到 [" + string.Join(",", normalSeen) + "]");
        Check("困难层数落在 7-11", hardRange, "取到 [" + string.Join(",", hardSeen) + "]");
        Check("普通 10/11/12 三个值都出现过", normalSeen.Count == 3);
        Check("困难 7..11 五个值都出现过", hardSeen.Count == 5);

        // StartRun 夹紧
        GameProgress.StartRun(12345, 12);
        Check("StartRun 接受 12", GameProgress.LastLayer == 12, "LastLayer=" + GameProgress.LastLayer);
        GameProgress.StartRun(12345, 99);
        Check("StartRun 超上限时夹到 13", GameProgress.LastLayer == GameProgress.MaxLastLayer,
            "LastLayer=" + GameProgress.LastLayer);
        GameProgress.StartRun(12345, 1);
        Check("StartRun 低于下限时夹到 7", GameProgress.LastLayer == GameProgress.MinLastLayer,
            "LastLayer=" + GameProgress.LastLayer);

        // 地图尺寸：公式 + 封顶 + 最后一层 10x10
        GameProgress.StartRun(1, 12);
        Console.WriteLine("--- 12 层本局，各层尺寸 ---");
        var table = new List<string>();
        for (int l = 1; l <= 12; l++)
        {
            (int rows, int cols) = GameProgress.MapSizeForLayer(l);
            table.Add("L" + l + "=" + rows);
            if (rows != cols) Check("L" + l + " 是方图", false);
        }
        Console.WriteLine("  " + string.Join("  ", table));

        Check("L1 = 7", GameProgress.MapSizeForLayer(1).Rows == 7);
        Check("L6 = 9", GameProgress.MapSizeForLayer(6).Rows == 9);
        Check("L10 = 13", GameProgress.MapSizeForLayer(10).Rows == 13);
        Check("L11 封顶 13（不是 14）", GameProgress.MapSizeForLayer(11).Rows == 13,
            "实际 " + GameProgress.MapSizeForLayer(11).Rows);
        Check("最后一层(12)是放射地 10x10", GameProgress.MapSizeForLayer(12).Rows == 10,
            "实际 " + GameProgress.MapSizeForLayer(12).Rows);

        // 困难 7 层：最后一层是第 7 层
        GameProgress.StartRun(1, 7);
        Check("7 层本局：L6 = 9", GameProgress.MapSizeForLayer(6).Rows == 9);
        Check("7 层本局：L7 是最后一层 → 10x10", GameProgress.MapSizeForLayer(7).Rows == 10,
            "实际 " + GameProgress.MapSizeForLayer(7).Rows);

        // 环境目录：最后一层只有放射地
        var lastEnvs = LostCompound.MapEnvironment.EnvironmentCatalog.ForLayer(12);
        Check("12 层本局的第 12 层只给放射地",
            lastEnvs.Count == 1 && lastEnvs[0].Type == LostCompound.MapEnvironment.EnvType.RadioactiveArea,
            "拿到 " + lastEnvs.Count + " 个");

        // EnterNextLayer 封顶
        GameProgress.StartRun(1, 12);
        for (int i = 0; i < 20; i++) GameProgress.EnterNextLayer();
        Check("EnterNextLayer 封顶在 LastLayer", GameProgress.Layer == 12, "Layer=" + GameProgress.Layer);

        // Restore 顺序：先定 LastLayer 再夹 Layer
        GameProgress.Restore(11, 12, 999);
        Check("Restore 11/12 → Layer 11", GameProgress.Layer == 11, "Layer=" + GameProgress.Layer);
        GameProgress.Restore(12, 7, 999);
        Check("Restore 12/7 → Layer 夹到 7", GameProgress.Layer == 7, "Layer=" + GameProgress.Layer);
        Check("Restore 后 LastLayer = 7", GameProgress.LastLayer == 7, "LastLayer=" + GameProgress.LastLayer);

        // 难度
        Difficulty.Reset();
        Check("默认难度是普通", Difficulty.Current == GameDifficulty.Normal);
        Check("普通 IsHard = false", !Difficulty.IsHard);
        Difficulty.SetForDebug(GameDifficulty.Hard);
        Check("切到困难", Difficulty.IsHard && Difficulty.NameOf(Difficulty.Current) == "困难");
        Difficulty.Restore((GameDifficulty)99);
        Check("读到不认识的难度 → 退回普通", Difficulty.Current == GameDifficulty.Normal,
            "Current=" + Difficulty.Current);

        Console.WriteLine();
        Console.WriteLine("=== " + _pass + " passed, " + _fail + " failed ===");
        System.Environment.Exit(_fail == 0 ? 0 : 1);
    }
}
