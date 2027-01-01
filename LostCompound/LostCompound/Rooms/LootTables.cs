// 作者：Hyberty
// 联系方式：3455714242@qq.com

using LostCompound.Items;
using LostCompound.MapEnvironment;
using LostCompound.Items.Materials;
using LostCompound.Items.Consumables;
using LostCompound.Items.Containers;

namespace LostCompound.Rooms
{
    /**
     * Author:  Hyberty
     * OOP牛逼
     */
    public static class LootTables
    {
        /**
         * 根据环境类型返回该环境下可能掉落的道具列表。
         * 每次调用都新建一个 List 并放入新的道具实例，所以调用方（宝箱/空房）
         * 拿去加进背包后不会影响后续抽取。
         */
        public static List<Item> GetLootTable(EnvType envType)
        {
            List<Item> items = [];

            switch (envType)
            {
                case EnvType.None:
                    // 空环境（EnvironmentFactory.Create 返回 null）：**故意返回空表**。
                    // 这里原先有一句 `Console.WriteLine("请调试！ 这是一个空环境!")` ——
                    // 已删除，理由不是「不好看」，而是它与事实矛盾且帮不上忙：
                    //   1. 正常玩法**走不到**这个分支。两个选环境的菜单（GameLobby / DebugMenu）
                    //      都只列 EnvironmentCatalog.All 里**已实现**的环境；EnvType.None 与
                    //      「枚举里有、工厂没实现」的环境都进不了 catalog。所以这不是一个
                    //      「玩家会遇到的缺表」，只有将来有人往 catalog 里加了没有工厂分支的名字时才会出现。
                    //   2. 真出现时，那句话里也没有任何可用信息（不说是哪个环境、也不说该做什么），
                    //      玩家只会看到一行像崩溃残留的英文/中文混排。
                    //   3. 兜底掉落**不该**放在这里：本方法按设计就是「环境 → 该环境专属掉落表」，
                    //      给 None 塞一份材料表等于让「环境没实现」这件事静默地继续能玩下去，
                    //      正是 EnvironmentCatalog 注释里要防的那种静默失效。缺环境就该按缺环境处理
                    //      （空房什么都不掉，起点补给独立抽取）。
                    break;
                case EnvType.LavaWaterfall:
                    // 熔岩瀑布环境：掉落的特殊道具
                    items.Add(new Sulphur(1));
                    items.Add(new Sulphur(2));
                    items.Add(new Charcoal(1));
                    items.Add(new WhitePhosphorus(1));
                    items.Add(new RedPhosphorus(1));
                    items.Add(new RedPhosphorus(2));
                    items.Add(new Wood(5));
                    items.Add(new Wood(5));
                    items.Add(new Wood(5));
                    break;
                case EnvType.FloodedCavern:
                    // 设计文档 5.2：水淹洞穴的空房间是「水瓶」的正式来源，这里就是那条来源。
                    //
                    // 沿革：早期为了让新增的水瓶/金属/硫酸有个地方测试，曾在熔岩瀑布分支里
                    // 临时塞过这三样。现在水淹洞穴做好了，它们各自回到文档规定的来源 ——
                    // 水瓶 = 本环境，金属 = 矿洞开采（尚未做），硫酸 = 合成（配方 1 已接）。
                    items.Add(new WaterBottle(1));
                    items.Add(new Sand(2));
                    items.Add(new GlassJar(1));
                    break;
                case EnvType.Desert:
                    // 设计文档 5.3 第 1 条「无法获得除沙子以外任何道具」。
                    // Hyberty裁定：**所有来源都只给沙子** —— 所以宝箱 / 空房也只放沙子。
                    items.Add(new Sand(5));
                    break;
                case EnvType.FoggedCity:
                    items.Add(new Coffee(1));
                    items.Add(new Metal(1));
                    items.Add(new GlassJar(1));
                    items.Add(new RedPhosphorus(1));
                    break;
                // 其余环境（矿洞/墓地/放射性区域/雾都城市）尚未实现，
                // 等做出来后再在这里补各自的掉落表。
                default:
                    // 未知环境默认返回空列表
                    break;
            }
            return items;
        }

    }
}
