// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.Items;
using LostCompound.MapEnvironment;
using LostCompound.Monsters;
using LostCompound.Tools;
using LostCompound.Rooms;

using LostCompound.Tools.Players;

namespace LostCompound.Rooms.Types
{
    public sealed class FightRoom : Room
    {
        public FightRoom(Environment environment) : base(RoomType.Fight, environment)
        {
        }

        public override void OnEnter(Player p)
        {
            if (!IsCleaned)
            {
                Console.WriteLine("有敌人！");
                // 层数：读全局进度（CONVENTIONS 2.11 / DESIGN §6.2 的「出现层数」口径）。
                // 以前这里是 `const int CurrentLayer = 1` —— const 是编译期烧死的数字，
                // 运行时根本没有这个变量，所以第 N 层永远刷第 1 层的怪（盾兵永远 10 血）。
                // 现在换层由 GameProgress.EnterNextLayer() 负责；本房间**只读不写**。
                int currentLayer = GameProgress.Layer;

                // 注意：类 Tools 与命名空间 LostCompound.Tools 同名，简单名 Tools 会被解析成
                // 命名空间，因此这里必须写全限定名 LostCompound.Tools.Tools。
                // 战斗中敌人列表会变化，按入场数量结算额外材料。
                var monsters = MobSpawner.Spawn(EnvKind, currentLayer, firstFight: p.FightCount == 0);
                int initialCount = monsters.Count;
                BattleResult result = LostCompound.Tools.Tools.RunBattleWithResult(p, monsters, Environment);

                if (result != BattleResult.Victory) return;

                if (Environment != null)
                {
                    foreach (Item it in Environment.GetBattleLoot())
                    {
                        p.AddItem(it);
                    }
                }

                p.GrantExtraMaterials(initialCount);
                IsCleaned = true;
            }
            else
            {
                Console.WriteLine("这里还留着战斗的痕迹。");
            }
        }
    }
}
