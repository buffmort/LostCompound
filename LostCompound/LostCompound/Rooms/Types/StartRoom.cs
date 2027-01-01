// 作者：Hyberty
// 联系方式：3455714242@qq.com

using Environment = LostCompound.MapEnvironment.Environment;
using LostCompound.MapEnvironment;
using LostCompound.Items;
using LostCompound.Tools;
using LostCompound.Rooms;

using LostCompound.Tools.Players;

namespace LostCompound.Rooms.Types
{
    public sealed class StartRoom : Room
    {
        // 本层起点已结算，即使当前难度没有补给也不在重访时补发。
        private bool _startItemsGiven;

        public StartRoom(Environment environment) : base(RoomType.Start, environment)
        {
            IsVisited = true;
        }

        public override void OnEnter(Player p)
        {
            IsCleaned = true;

            if (_startItemsGiven) return;
            _startItemsGiven = true;
            p.TryGiveRecoveryGift();
            GiveStartItems(p);
        }

        public override void OnLeave(Player p)
        {
            // 空实现
        }

        /// <summary>
        /// 读档专用：这个房间的「本层开局道具是否已发放」。
        /// 存档时要读它 —— 否则读档回来再进起始房间会**再发一轮开局三选一**，等于白送。
        /// </summary>
        internal bool StartItemsGiven => _startItemsGiven;

        /// <summary>
        /// 读档专用：恢复上面那个标记。
        /// 用 `internal` 而不是 `public`：只有同一程序集里的存档代码该调它 ——
        /// 公开出去就等于允许游戏逻辑在任何地方重置「已发放」，那正是它防的事。
        /// </summary>
        internal void RestoreStartItemsGiven(bool given) => _startItemsGiven = given;

        private void GiveStartItems(Player p)
        {
            var packs = SupplyPack.Draw(EnvKind, p);
            string[] choices = ["起点补给", .. packs.Select((pack, i) => $"{i + 1}. {pack}"), "0. 放弃补给  本局 STR +0.3"];
            while (p.IsAlive)
            {
                string input = p.ReadSupplyChoice(choices);
                if (input == null) return;
                if (!int.TryParse(input, out int index) || index < 0 || index > packs.Length)
                {
                    Console.WriteLine($"请选择 0～{packs.Length}。");
                    continue;
                }
                if (index == 0)
                {
                    p.GrowBaseStr(0.3);
                    Console.WriteLine("基础 STR +0.3");
                    p.RefreshStatus();
                    return;
                }
                var pack = packs[index - 1];
                if (p.TryTakePack(pack.Items, pack.Cost)) return;
            }
        }
    }
}
