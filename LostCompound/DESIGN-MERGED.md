# LostCompound 统一设计文档（当前实现版）

作者：Hyberty  
联系方式：3455714242@qq.com

本文件是 LostCompound 唯一权威设计文档。第一至八章记录当前设计裁定与实现状态，调整玩法或数值时同步修改正文和代码；发现不一致时，应明确记录并核对。附录保留原设计的叙事、设计动机、原定机制与历史裁定，其中过时的数值及实现状态仅供追溯，冲突时以正文为准。源码存在不等于已经完成完整实战验证。

## 一、游戏概述与流程

- 单窗口双栏按字符宽度分配。右上固定四行角色信息，依次显示层数、环境和房间，当前与最大生命，STR 与 ATK，DEF 与护盾。宽度足够时显示玩家名。右下显示地图和状态效果，无效果时扩展地图，低于 19 行时收起图例。
- 探索和战斗共享底部行动栏，探索时收起敌人区，房间记录不写入操作菜单。标题使用灰色分隔线，青色标记按键与当前位置。血条与当前血量常红，血量不超过 30% 时加粗亮红。伤害用浅红，防御与护盾用蓝，力量与攻击力用橙，治疗用绿，负面状态数值用紫，获得道具时仅名称用金色。关闭高亮后仍可通过编号和标签辨认。
- 战斗左栏顶部按敌人列出普攻目标编号、生命、盾、意图与普攻结果。无法普攻的敌人显示 [-]。探索和战斗记录按时间从上到下排列，最新一条贴近日志区底部，行动与输入固定在下方。起点补给只展示本轮选项，领取结果留在日志里。子菜单临时借用显示空间，返回后恢复记录。选敌提示显示在输入处。

- C# / .NET 10 控制台 Roguelike。Hyberty 是作者遗留的 AI，成为底层逻辑并困在循环中，想找人一起玩。
- 普通 10–12 层，困难 7–11 层，开局随机决定总层数并保存。地图 7×7 起，前六层每两层扩大一格，此后每层扩大一格，上限 13×13，放射性区域固定 10×10。
- 相邻两层环境不能相同，隔一层可以再次出现。第 1 层固定熔岩瀑布，最后一层固定放射性区域，倒数第 3 层固定矿洞，普通额外在倒数第 6 层固定矿洞。其他层自选时排除当前环境，随机时按剩余权重抽取。按雾都城市、水淹洞穴、沙漠、墓地的顺序，第 2～4 层权重为 40/25/25/10，第 5～7 层为 25/35/20/20，第 8 层起为 15/5/35/45。
- 击败当前 Boss 后输入 -1 换层，不能返回前一层。普通回复至满血，困难恢复最大生命的 50%，上限为最大生命。
- 初始属性 HP 100、STR 3、ATK 20、DEF 5。每层起点物资三选一，详见 §2.2。普通默认免费，Hard 首层免费、之后付费，Fatal 两阶段均付费。放弃补给获得本局基础 STR +0.3。
- 普通和 Hard 的非沙漠层各有 25% 概率升级一个候选，等概率附赠热硫罐、毒气弹、压缩沙瓶或碘片一件。普通仅高级方案收费，Hard 按原层数收费。
- 付费补给可选 0 放弃。同轮随机分配不同代价：扣 5 HP、扣 3 生命上限（仅超出时截断当前生命），或下场战斗获得 3 层流血（2 回合）、锈蚀（3 回合）、缺氧（3 回合）、易伤（整场，受伤 +3%）之一。扣血不能致死，上限至少保留 1。背包放不下整份则不扣费。待触发状态随存档保存，只在下场开战时施加一次。
- 战斗每回合开始时清理上一回合之前的日志，胜利时只保留最后一回合和结算。仅刷新日志区，不清除对局记录。
- 玩家血条上半格蓝色为护盾，下半格红色为生命，均按生命上限绘制。护盾为零时隐藏盾值，非零时优先显示在血条旁。受击合并显示生命和护盾损失，沙葬者吞沙与回血合为一行。
- 致死伤害结算后，角色栏的 HP 最低显示为 0，对局记录仍保存实际结算值。
- 合成台只提示临时解锁数量并列出可制作项，完整材料需求在合成菜单查看。
- 玩家通过战斗、收集材料、合成与升级逐渐成长。开局解锁配方 0，战斗中可消耗行动合成。合成台临时补充配方范围依当前 Player.Crafting 与 RecipeBook 规则，当前合成台全集为配方 0、1。
- 主界面、新游戏、成功读取存档及换层时显示进度条过渡动画，进度依次跳至 0%、15%、40%、65%、90%、100%，总时长随机 1–1.5 秒，各阶段停顿随机。换层清除旧界面，在终端中央显示进度及阶段提示，之后重建分栏界面。终端适配器和重定向输出跳过动画。
- 地图默认只显示已到访房间及其相邻可通行房间。持有罗盘（背包或饰品栏）时，当前楼层完整地图可见，失去该道具后恢复正常迷雾；揭图只影响绘制，不改变房间的访问或清理状态。
- Debug 主菜单独立提供「进入调试楼层」，自选难度、当前层、总层数与地形，从该层起点进入完整探索。可正常移动、战斗、触发房间事件和换层；退出、死亡、通关均不改写正式存档和玩家档案，返回主菜单恢复原有全局配置。
- 主菜单可打开图鉴，记录正式对局亲自遭遇的怪物、见过的道具及进入的地形。怪物显示首次遭遇楼层与当时的属性；道具显示基础信息和已有装备效果说明。图鉴写入独立玩家档案，跨死亡、通关与存读档保留，未发现内容不显示，调试模式不登记新发现。
- 普通难度首次进入水淹洞穴时，Hyberty 赠送热硫罐 ×1 并提示用法。
- 主要源码：[GameProgress](LostCompound/Tools/GameProgress.cs)、[EnvironmentCatalog](LostCompound/MapEnvironment/EnvironmentCatalog.cs)、[Player.UI](LostCompound/Tools/Players/Player.UI.cs)、[ProgressUnlocks](LostCompound/Tools/ProgressUnlocks.cs)。

## 二、难度及通关

普通一周目最终房有窗户。连续两个大回合各使用一次耐久大于 0 的镐子可破窗逃离，按通关处理并解锁困难。首次遭遇 Hyberty 时不提示镐子或窗框，并在玩家档案中记录遭遇；再次挑战时，放射性区域及最终房会提示镐子与窗框。通关后的普通周目、困难及 Fatal 的正式决斗中使用镐子时，Hyberty 告诉玩家窗户已修好，本次使用消耗行动且追加跳过玩家下一回合，镐子不损耗耐久，也不触发采矿。

困难通关后可解锁 Fatal。Fatal 分两阶段，第一阶段采用普通难度规则，第二阶段重建地图并采用困难规则；前阶段怪物伤害倍率 1，后阶段一般为 1.3，末层 1.5，最终 Hyberty 额外 5% 减伤。

通关里程碑由 ProgressUnlocks 统一读取。第 1 次解锁困难及自选环境次数，第 2、4 次增加背包容量并赠送玻璃罐，第 9 次基础 DEF +10，第 10 次基础 HP +20。自选里程碑为 1、3、5、7 次。第 2 次通关解锁配方 1，第 5 次通关解锁配方 2，旧档续局时按累计通关次数自动补齐这两档配方。配方 3 仍由 Fatal 通关解锁。

## 三、战斗与环境

- TUI 仅突出关键数值和短提示。伤害为红色，防御和护盾为蓝色，恢复与可击杀提示为绿色，拾取时仅道具名为黄色。意图「打 15」只将 15 标红。对话和伤害明细使用默认文字颜色。地图保留符号配色和图例，终端适配器继续输出纯文本。
- 探索时可走方向合并成一行，快捷栏仅显示已绑定的键位。
- 窗口尺寸变化时重新排版。地图以玩家为中心，移动时整张地图反向平移，边缘以空白补齐。优先显示完整墙体，空间不足时每格用房间符号和门向线条表示，视野外的房间随移动进入画面。日志按中英文显示宽度自动换行，续行沿用原文对应位置的颜色。房间记录按换行后的行数分页，跨页续行也保留颜色。存档与实测日志保留原文。

- 回合结算偏向玩家：怪物状态与玩家增益在回合开始结算；回合开始时已有的玩家负面状态在玩家行动（含额外行动）完成后、怪物行动前结算。当回合怪物新施加的负面状态在下一回合玩家行动后首次结算；玩家先击败全部敌人则直接获胜。

- 单个可选目标自动选中，多目标继续使用从 0 开始的编号。所有环境中指令 8 直接打开当前可合成配方列表，复用正常合成的配方条件与生命代价；岩浆怪战斗提示遇水效果。龙三连击仍独立结算各次伤害，日志合并显示总伤害。击败楼层 Boss 后可继续探索、整理背包、合成或输入 -1 换层。
- 探索和战斗的背包均可输入 -2 丢弃道具。选择编号后直接丢弃，堆叠多件时先选择数量。输入 -1 可取消，无二次确认，不消耗行动。

- 信息框通过 `ITacticalInfoProvider` 统一读取当前环境和已装备饰品的实时信息。超过三行时按 9 翻页，不消耗行动；物品获取、装备变化和状态变化播报进入日志框。放射性区域仅在持有盖革计数器时显示辐射间隔及倒计时。
- 探索房间保留房间事件日志的最近内容及完整 Hyberty 探索对话。打开背包、合成、饰品等菜单后回到探索界面，会恢复该房间记录。探索中输入 10 可分页查看记录；当前楼层的记录随存档保留，再次进入房间时可回看。回看不重复触发剧情、停顿或消耗行动。
- 进入高温房间时在日志提示，探索与战斗日志框标题显示「高温」，信息栏显示水量和力量惩罚。探索背包在选定道具或返回时清除旧清单，保留道具结果；加载条与血条统一以 `█` 和 `-` 显示进度。

玩家普攻采用 `2 + STR × √ATK`。攻击意图保留「打 X」原伤，并显示预计掉血。按当前属性、难度、环境、装备和状态估算，连击逐段应用 DEF，多名敌人依次抵扣同一份护盾，跳过行动的敌人不参与估算。只预估已确定的直接伤害，不预判随机格挡、额外行动、持续伤害或后续状态变化。双方共用 DEF 减伤系数，普通 0.25，困难 0.5；护盾抵扣最终伤害。机制真伤不消耗护盾或触发普通受伤回调。环境辐射以后台时间推进，非环境辐射按回合处理。战斗有 Buff、环境、意图、玩家回合、额外行动、怪物回合等结算阶段。

玩家主动防御获得的护盾不随层数变化，普通为 `5 + 0.5 × DEF`，困难为 `5 + DEF`，剩余护盾持续至下一回合结束，战斗结束时清除。重复防御刷新持续时间。玩家和怪物的护盾均不叠加，取当前剩余值与新护盾值中较高者。怪物获得的护盾保护下一轮玩家行动，随后在怪物阶段开始时统一清除，即使怪物跳过行动也会过期。

七种环境均有实际类及环境工厂登记。具体规则见下表和源码附录。

| 环境 | 当前规则 |
|---|---|
| 熔岩瀑布 | 普通掉水 3–7、困难 15–20；缺水 STR 惩罚系数 0.006 / 0.01；岩浆事件损水 25 / 40 |
| 水淹洞穴 | 水位整层共享，达到 15 玩家死亡；普通开战水位上限 8，涨潮者战上限 4（首次自然涨水前），胜利排水 3；水位涨 1/涨 2/不变概率 50/10/40，困难 40/20/40；热硫封堵 3/2 回合 |
| 雾都城市 | 玩家有追加行动机制；怪物生命倍率已经恢复为 1；环境受伤倍率 1.1/1.2，咖啡几率 70%/50% |
| 墓地 | 初始恐惧 20，每点恐惧使玩家 ATK +1，超过 100 死亡。每回合恐惧增加 2/5，受到攻击 5/10，平复 3/5 |
| 矿洞 | 换镐子消耗当前 HP 的 50%/70% |
| 沙漠 | 采沙 5/3 |
| 放射性区域 | 固定最后一层，普通最少矿脉 3，困难 2；挖矿产量 3–5/1–3；独立辐射线程 |

### 三点一、难度数值表

以下取自 DifficultyValues，属性名与代码对应，参数 playerHpRatio 为当前 HP/最大 HP。

| 配置 | 普通 | 困难 |
|---|---:|---:|
| HybertyGrowthPeriod | 5 | 3 |
| HybertyBurnCount | 1 | 2 |
| HybertyBleedDamage | 1 | 2 |
| HybertyDuelHp | 256 | 512 |
| BossHealthMultiplier（当前层 x） | 1 + 0.07x | 1 + 0.10x |
| NormalHealthMultiplier（普通怪，第 5 层起） | 1 + 0.03 × max(0, x − 4) | 1 + 0.05 × max(0, x − 4) |
| 精英怪生命倍率（做题蠕虫除外） | 1 + 0.05x | 1 + 0.08x |
| 做题蠕虫生命倍率 | 1 + 0.10x | 1 + 0.05x |
| FoggedCityDamageMultiplier | 1.1 | 1.2 |
| CityCoffeeChance | 0.7 | 0.5 |
| CoffeeTurns | 15 | 10 |
| CemeteryFearPerTurn | 2 | 5 |
| CemeteryFearPerAttack | 5 | 10 |
| CemeteryCalmPerTurn | 3 | 5 |
| HybertyDuelDamage | 22 | 30 |
| HybertyTripleHitDamage | 1 | 1.5 |
| HybertyDamageCapBypassRatio | 0.20 | 0.10 |
| HybertyLifeDrainRatio | 0.05 | 0.10 |
| DefCoefficient | 0.25 | 0.5 |
| RadiationIntervalMultiplier | 1.0 | 0.5 |
| NonEnvRadiationDamage | 1.0 | 2.0 |
| SandPerDig | 5 | 3 |
| WaterDropMin | 3 | 15 |
| WaterDropMax | 7 | 20 |
| LavaStrPenaltyPerWater | 0.006 | 0.01 |
| LavaEventWaterLoss | 25 | 40 |
| NormalCavernBattleStartWaterCap | 8 | 不适用 |
| NormalCavernVictoryWaterDrain | 3 | 不适用 |
| WaterLevelPlusOnePercent | 50 | 40 |
| WaterLevelPlusTwoPercent | 10 | 20 |
| FusionSulphurPlugTurns | 3 | 2 |
| MinOreVeins | 3 | 2 |
| MineMinCount | 3 | 1 |
| MineMaxCount | 5 | 3 |
| CraftHpCost | 0 | 2 |
| LastLayerCraftCost | 2 | 3 |
| LavaSlimeImmunity | 0.30 | 0.50 |
| LeechDrainRatio | 0.70 | 1.00 |
| WhitePhosphorusDot | 4 | 3 |
| WhitePhosphorusHit | 12 | 10 |
| WhitePhosphorusSplash | 3 | 2 |
| GasBombBleedDamage | 3 | 3 |
| GasBombHit | 10 | 8 |
| GasBombBleedTurns | 2 | 2 |
| GasBombSelfDamage | 2 | 3 |
| RedPhosphorusBleedDamage | 3 | 3 |
| BleedMaxDamagePerTurn | 7 | 10 |
| PiranhaBiteDamage | 5 | 10 |
| DiverZombieDebuffChance | 0.50 | 0.70 |
| CamelPhaseThroughChance | 0.20 | 0.30 |
| LavaSlimeWaterBottleRatio | 0.70 | 0.50 |
| MineEntryHpRatio | 0.50 | 0.70 |
| DecompressionAtkPenalty | 2 | 5 |
| AlkalosisDamage | 2 | 3 |
| MuddyWaterTurns | 1 | 2 |

### 游戏设置

主菜单输入 9 进入设置，输入编号并回车切换，自动保存到 profile.json，所有对局共用。0 返回，7 恢复默认设置，不清除进度和快捷键绑定。

| 编号 | 选项 | 默认 | 效果 |
|---|---|---|---|
| 1 | 战斗速度 | 正常 | 慢速等待两倍时间，快速减半，瞬间取消战斗日志停顿 |
| 2 | 剧情速度 | 正常 | 慢速每句 2 秒，正常 1 秒，快速 0.5 秒，瞬间不等待 |
| 3 | 伤害预览 | 开启 | 控制普攻预览与敌方预计扣血，保留意图和选敌编号 |
| 4 | 颜色高亮 | 开启 | 控制终端界面配色 |
| 5 | 快捷栏显示 | 开启 | 仅控制主操作菜单的快捷栏可见性 |
| 6 | 单键操作 | 开启 | 关闭后用编号加回车。在背包输入 Q0 绑定或解绑第 0 项，主菜单之外的战斗、探索界面输入 Q 并回车使用，F 和 G 同理 |

战斗日志显示实际掉血和护盾吸收量。开启对局记录时，普通伤害结算的原值、防御减免、其他修正、护盾、即时和延迟伤害按每击写入 DAMAGE。高温材料倒计时合并为一行，转化时只显示实际获得的物品。自动存档成功时静默，主动退出仍提示保存结果。

### 键盘操作

单键探索时，行动栏只显示可走方向和 [C] 菜单。展开后显示操作、已绑定的快捷栏及当前可用的魔法台或下一层入口，X 或 C 收起。原快捷键在收起时仍可用。

地图用 WASD 或方向键移动，关闭单键操作时用 WASD 加回车。探索按 1 背包、2 合成、3 饰品、4 快合、0 存档退出。E 切换武器，R 查看房间记录，M 使用魔法台，N 前往下一层。按 / 后可输入完整编号并回车。测试适配器沿用原数字指令。

- 开启单键操作后，探索按 C 打开行动菜单，方向键按实际行列移动，Z 确认，X 返回。战斗用方向键选行动或目标，Z 确认，C 打开背包。行动菜单的选中项以 `> ` 标记并反色显示。战斗右栏默认展示敌方生命条，按本场已见最高生命计算，Tab 切换地图。补给、配方、饰品和武器列表也支持方向键选择。多位编号可用 / 输入。
- 探索按 1、战斗按 3 打开背包。↑↓ 移动，←→ 或 PgUp/PgDn 翻页，Z 或空格使用，X 返回，Delete 丢弃，整叠有多件时输入数量。回车不会使用选中的物品。普通药和万能药显示预计回复量和剩余次数。
- 无效战斗指令、无可攻击目标、取消转化、道具条件不满足均不消耗行动。破窗第一击和触发修窗惩罚仍算行动，同回合重复敲窗不算。未绑定或无可用库存的快捷键不会解除泥沙封包。
- 在背包中按 Q、F 或 G 绑定选中的可用道具，再按同一键解绑。快捷栏按道具 ID 随本局存档保存。耗尽后保留绑定，补货即可继续用。地图和战斗主菜单直接按对应键使用，沿用原有使用限制。
- 退格键（Backspace）返回可取消的子菜单，输入框有内容时先删字。Esc 仍可用。取消选敌不扣道具和行动，必选事件仍须完成。
- 主菜单输入 255 开启调试，或在地图和战斗中按 / 输入 255 并回车。开启后地图和战斗主菜单中以 1 开头的三位编号（如 127）输完即执行。单独的 1 按回车确认，也可用空格在探索中打开背包、战斗中攻击。普通模式和选敌仍是单键。
- 调试指令 127 永久增加 10¹² STR，避免伤害乘算溢出。
- 普攻预览按本次命中的防御、护盾、附魔、增伤与首领限伤计算，显示实际可扣的 HP，能直接击杀时标绿。不计命中后触发的额外效果与后续流血。

Hyberty 对话期间按空格提前显示下一句。剧情和战斗停顿结束时清除积压按键，避免误操作。

### 魔法台与剑附魔

首次通关困难后，后续困难地图中每个普通空房、战斗房独立有 5% 概率变为魔法房，每层最多一间。随机排列候选房后判定，保留原有问号房、矿洞固定战斗及其他特殊房。未探索时显示 ?，到访后显示 M。在房内输入 11 可反复使用魔法台。旧档当前层保持原地图。

探索和战斗按 E（原编号 12） 打开独立武器槽，选择背包中的剑装备，-1 卸下，0 返回。武器槽仅容纳一把剑，不占背包或饰品格。空手可普攻。只有槽内武器提供属性、命中效果和附魔，辐射剑也仅在装备期间造成辐射伤害。铁剑、磷化剑、辐射剑每把只能附魔一次，合成新剑不继承。作为材料使用前需要先卸下。

战斗中装备、切换、卸下武器消耗一次行动并清空致命节奏，取消不消耗行动。满包可直接换剑，卸下需空位。玻璃化碎裂后变为空手。武器槽单独存档，旧档优先迁移手选主武器，其余剑移回背包，战斗计数和目标状态不跨战斗。

魔法台显示每把剑的生效状态及材料持有量/需求量。战斗菜单显示当前附魔，致命节奏显示下一击加成，玻璃化提示下一击后碎裂。循环泵按剑的实例追踪战斗中换位和碎裂，不复制已装备的剑，也不恢复已碎的剑。

| 附魔 | 材料 | 效果 |
|---|---|---|
| 白磷化 | 白磷 ×3 | 普攻对目标叠 1 层，每大回合状态结算时按层数造成穿透伤害，无上限。 |
| 放射化 | 放射性矿物 ×1 | 免疫携带矿石的辐射，普攻命中后目标本场后续受伤 ×1.35，不重复叠乘。 |
| 致命节奏 | 木头 ×5、金属 ×3 | 首击正常，后续每击线性 +10%，无上限。整轮没有用该附魔攻击则清零。 |
| 易伤 | 金属 ×2 | 额外加一次该剑 ATK 对普攻的伤害贡献，按有无这部分 ATK 的伤害差计算，额外忽略目标 50% 正 DEF。 |
| 玻璃化 | 沙子 ×3、白磷 ×1 | 下一次普攻基础伤害 ×10，仍受护盾和首领限伤影响。攻击后剑永久碎裂，循环泵不能恢复。 |

## 四、Hyberty

剧情台词统一维护于 [HybertyDialogue.cs](LostCompound/Tools/HybertyDialogue.cs)。正式通关后按破窗、普通决斗、困难决斗、Fatal 最终决斗分别展示结局，Fatal 首阶段展示过渡对话；结局台词可独立编辑。

### 四点一、玩家认识 Hyberty 的剧情线

Hyberty 绝不在雾都城市出现。进入雾都只记录到访，不增加相遇次数。到访后，从第 4 次相遇起，在其他环境满足每层首次相遇条件时优先播放一次雾都话题（ID 17）。普通模式通关后仍可触发，按玩家档案跨局去重。Hyberty 宁愿放弃出口，也不愿再回到恒水中学所在的城市。

| 阶段 | 玩家接触的剧情 |
|---|---|
| 普通首次相遇 | 首次探索普通房间时交流，Hyberty 表现为同样被困的陌生人，介绍自己。每个玩家档案只播一次。 |
| 第 2–3 层 | 询问玩家情况，谈及寻找出口，并逐渐表现出对迷宫的熟悉。若进入水淹洞穴，普通难度首次进入时收到热硫罐与使用提示。 |
| 第 4–7 层 | 随机交流游戏、时间、独处和休息等话题，逐渐积累信任。 |
| 第 8 层起 | 随机谈及离开、告别等话题，增加悬念。 |
| 最后一层起点 | Hyberty 告诉玩家只剩最后一扇门，有件事要当面说。 |
| 首次进入最终房 | 揭晓 Hyberty 就是最终 Boss。他说「想从这里出去的话，还得过我这一关。」「准备好了吗？」首次相遇不透露破窗方式。 |
| 首次失败后重试 | 放射性区域出现镐子与窗框线索；在最终房门外可以搜查维修箱并组装镐子（普通难度、未使用过该维修箱）。 |
| 结局「窗外」 | 破窗后玩家自动移到 B 房上下左右相邻的一格，优先落在地图内的空地。若四周没有空地，落在相邻格。落地时不触发房间事件，地图短暂停留后播放结局。Hyberty 留在房间中并希望玩家再次回来，解锁困难。 |
| 结局「再见」 | 正式普通决斗获胜后，Hyberty 表示期待再次切磋。 |
| 结局「循环」 | 困难通关，Hyberty 坦白无法关闭这个世界，解锁 Fatal。 |
| Fatal | 击败第一阶段后世界再次生成，第二阶段决斗结束后展示结局「9223372036857745807」，保留开放式结尾。 |

正式决斗中尝试用镐子破窗后，显示以下已裁定台词：

> Hyberty：嗯？你还记得那个窗户啊。
>
> Hyberty：上次你走后，我顺手把它修好了。
>
> Hyberty：这次应该能打得久一点了。

普通模式每局首次结算空房、战斗房或宝箱房时触发相遇，之后首次结算这些房间时有 25% 概率再次相遇。每次播完一轮相遇对话，玩家档案中的 count 增加 1。第 1 次打招呼，陌生人在自报姓名前以「???」显示。第 2–10 次用基础招呼，第 11–15 次逐渐简短，第 16 次起按顺序循环播放「o/」「你好」等短句。

普通首次通关前，从第 4 次相遇开始，每层首次相遇可接一段未读剧情。随机剧情共 16 段，按第 1–3、4–7、8 层起分池，已读 ID 随玩家档案跨局保留。剧情用尽后仍会循环短招呼并累计 count。最后一层起点、最终 Boss、补给留言和结局独立于相遇计数。回看房间记录不计数，调试楼层单独记录。台词直接进入日志，正式游戏逐句停顿 1000ms，终端适配器及重定向输出跳过停顿。对话不占用回合或要求额外输入。重试最终战时 Hyberty 会认出玩家。困难与 Fatal 逐步揭晓循环的真相。

普通探索重逢时优先使用未读的跨局回忆，替代当次招呼。首次死亡、连续三次死于沙葬者、连续两次死于崔主任、连续两次死于其他同种怪物、首次通关各有一段。仅怪物行动直接致死计入连续次数，其他死因和通关清零，保存退出不影响记录。雾都不触发相遇。

### 四点二、战斗机制

怪物联动按行动顺序结算。

- 崔主任存活且未被控时，做题蠕虫意图 0 仍显示 0。昏倒后被拍醒，直接失去 5 HP，活着才做题并获得 2 层锐化，不攻击。
- 盾兵给当前 HP 最低的存活队友加盾，同血优先靠前者，出手时重选。
- 沙葬者规划吞噬时若玩家无沙，优先锁定当前 HP 最低的非首领同伴。吞下后本场普攻 +2，仅成功一次。若目标提前死亡则扑空，不临时转攻玩家。其余吞噬沿用原规则。
- 龙死亡后，龙骑士在后续攻击意图生成时有 25% 概率连刺两次，每击仍减半、分别结算。龙在本回合死亡不会临时追加攻击。
- 涨潮者每满 5 点水位，直接攻击 +1，堵水后改用的撞击同样生效。

进入 Hyberty 战斗时，背包中每组超过 10 的道具数量降至 10。调试战斗可独立选择普通、困难、Fatal 第一或第二阶段、当前楼层、总层数、地形及战斗类型（自选怪物、按该层刷普通怪或本层 Boss）；可直接挑战 Hyberty 正式决斗或破窗阶段。调试结束恢复原层数、总层数、种子及难度，调试遭遇不写入正式玩家档案。

破窗阶段 HP = (入场 HP × 20 + 7810.8) × max(入场 HP / 最大 HP, 0.4)，打 37，普通攻击与生命扣除交替。第一回合用镐子撬松窗框，下一回合再次使用才可破窗。同回合额外行动不能完成破窗，间隔一回合后需重新开始。破窗成功结束战斗，不需击杀。

正式决斗基础 HP 普通 256（2⁸）、困难 512（2⁹）；基础伤害普通 22、困难 30。普攻伤害按斐波那契增长（5/3 回合，佩戴 Hyberty 变量时 7 回合）。单次受伤上限为 (当前 HP + 最大 HP) × 10%，当玩家 HP 低于 20%/10% 时取消限制。所有 Boss（包括 Hyberty 的两种阶段）开战时生命再乘当前层系数：普通为 1 + 0.07 × 层数，困难为 1 + 0.10 × 层数；与地形生命倍率相乘，并同步 Hyberty 的最大生命。

技能包括普通攻击、扣除玩家当前生命 5%/10%、盾 100 并跳过 2 回合、一次 DEF +10、烧背包 1/2 件、永久流血 1/2、三段攻击（每段普通 1、困难 1.5）、净化并恢复自身最大 HP 的 5%、让玩家跳过 1 回合、自身 HP <30 时处决。佩戴 Hyberty 变量时有 10% 几率挡下攻击，其余普攻乘 0.6。

## 五、当前全部已登记道具

下表按实际 ItemIds 与 ItemFactory 生成。效果栏为数值及效果代码摘要，完整规则包括 Player 分部类中的联动。登记代表存在可创建的类，获取渠道和实战完整性仍需要分别验证。

| ID | 名称 | 堆叠上限 | 当前效果/关键参数（代码摘要） | 实现 |
|---:|---|---|---|---|
| -1 | null | int.MaxValue | 随机 8 种效果：随机当前 HP、随机怪物 HP（0–500）、随机一组道具数量、基础 ATK（0–100）、STR（0–10）、DEF（0–10）、盾（0–5）或额外结算回合。 | [FatalItems.cs](LostCompound/Items/Consumables/FatalItems.cs) |
| 1 | 硫磺 | 99 | 高温 3 回合后熔化；使用减少目标热硫剩余回合 2。 | [Sulphur.cs](LostCompound/Items/Materials/Sulphur.cs) |
| 2 | 木头 | 99 | 高温 3 回合烧掉 1 个木头，生成木炭并重置计时。 | [Wood.cs](LostCompound/Items/Materials/Wood.cs) |
| 3 | 木炭 | 99 | 基础燃料，参与热硫合成及高温机制。 | [Charcoal.cs](LostCompound/Items/Materials/Charcoal.cs) |
| 4 | 热硫 | 99 | 使目标跳过 1 回合，群体伤害 10；水淹洞穴可堵水。 | [FushionSluphur.cs](LostCompound/Items/Consumables/FushionSluphur.cs) |
| 5 | 白磷 | 99 | 选中目标直接伤害普通 12/困难 10，流血 4/3 持续 2 回合，其余敌人溅射 3/2。 | [WhitePhosphorus.cs](LostCompound/Items/Consumables/WhitePhosphorus.cs) |
| 6 | 沙子 | 99 | 基础材料，可抵挡 Hyberty 燃烧背包一次，消耗 1 个。 | [Sand.cs](LostCompound/Items/Materials/Sand.cs) |
| 7 | 玻璃罐 | 10 | 容器和合成材料。 | [GlassJar.cs](LostCompound/Items/Containers/GlassJar.cs) |
| 8 | 水瓶 | 10 | 允许补水的环境可回满水量，并触发怪物遇水效果。 | [WaterBottle.cs](LostCompound/Items/Consumables/WaterBottle.cs) |
| 9 | 金属 | 99 | 使用永久 +1 DEF，可合成装备。 | [Metal.cs](LostCompound/Items/Materials/Metal.cs) |
| 10 | 硫酸 | 10 | 在 CanMine 允许的位置每瓶提取 2–3 个金属，最后一次按余量结算。每张地图随机分配 5–10 个金属，全图共享，随存档保留，游戏内隐藏总量和余量。无法提取时不消耗硫酸。 | [SulfuricAcid.cs](LostCompound/Items/Consumables/SulfuricAcid.cs) |
| 11 | 放射性矿物 | 99 | 非环境辐射，矿物代码参数间隔 5、每次 1，实际结算见难度与辐射规则。 | [RadioactiveOre.cs](LostCompound/Items/Materials/RadioactiveOre.cs) |
| 12 | 镐子 | 不可堆叠 | 耐久 20；挖矿消耗 2，连续两回合破窗，仅成功时消耗 1；正式 Hyberty 决斗使用会追加跳过玩家下一回合。 | [Pickaxe.cs](LostCompound/Items/Equipment/Pickaxe.cs) |
| 13 | 核电池 | 不可堆叠 | 充电后 STR +2，防降力量，致命时消耗电池并保留 1 HP，保护至下次行动结束，随后 5 回合各扣 1 HP。主动免疫 8 回合，期间禁止充电，结束后追加 15 回合辐射。金属和硫酸各 1 充电。 | [NuclearBattery.cs](LostCompound/Items/Equipment/NuclearBattery.cs) |
| 14 | 碘 | 99 | 碘片合成材料。 | [Iodine.cs](LostCompound/Items/Materials/Iodine.cs) |
| 15 | 碘片 | 5 | 每片抵挡 3 次辐射。 | [IodineTablet.cs](LostCompound/Items/Consumables/IodineTablet.cs) |
| 16 | 万能药 | 5 | 每片使用 2 次。每片首次最大 HP +10，每次恢复 27 HP、抵挡 2 次辐射（次数可累积）、随机缩短一个非永久负面状态 1 回合。 | [AdvancedMedicine.cs](LostCompound/Items/Consumables/AdvancedMedicine.cs) |
| 17 | 金属罐 | 10 | 放射金属罐合成材料。 | [MetalCan.cs](LostCompound/Items/Containers/MetalCan.cs) |
| 18 | 放射金属罐 | 10 | 饰品栏屏蔽非环境辐射；自身辐射参数间隔 10、每次 2。 | [RadioactiveMetalCan.cs](LostCompound/Items/Equipment/RadioactiveMetalCan.cs) |
| 19 | 热硫罐 | 5 | 完整继承热硫的击晕、群体伤害和堵水效果，密封保存不会冷却。 | [HeatSulphurCan.cs](LostCompound/Items/Containers/HeatSulphurCan.cs) |
| 20 | 药 | 5 | 每片 3 次；每次恢复 15 HP，不增加生命上限。 | [Medicine.cs](LostCompound/Items/Consumables/Medicine.cs) |
| 21 | 铁剑 | 不可堆叠 | ATK +7。 | [IronSword.cs](LostCompound/Items/Equipment/IronSword.cs) |
| 22 | 磷化剑 | 不可堆叠 | ATK +15，每次命中施加 1 点流血、持续 3 回合。 | [PhosphorusSword.cs](LostCompound/Items/Equipment/PhosphorusSword.cs) |
| 23 | 辐射剑 | 不可堆叠 | 武器槽 ATK +20、STR +3；普通每 2 回合、困难每回合承受 1 点机制伤害。 | [AdvancedEquipment.cs](LostCompound/Items/Equipment/AdvancedEquipment.cs) |
| 24 | 盔甲 | 不可堆叠 | DEF +8。 | [Armor.cs](LostCompound/Items/Equipment/Armor.cs) |
| 25 | 盖革计数器 | 不可堆叠 | 放在饰品栏可增加环境辐射间隔（按 RadioactiveArea.GeigerMultiplier）。 | [GeigerCounter.cs](LostCompound/Items/Equipment/GeigerCounter.cs) |
| 26 | 毒气弹 | 10 | 群体直接伤害 10/8，流血 3 持续 2 回合，自伤 2/3。 | [GasBomb.cs](LostCompound/Items/Consumables/GasBomb.cs) |
| 27 | 斗篷 | 不可堆叠 | DEF +5，受伤减免 20%，承受 50 次实际伤害后破损。 | [Cloak.cs](LostCompound/Items/Equipment/Cloak.cs) |
| 28 | 盾 | 不可堆叠 | 每回合提供 3 点护盾，与其他护盾取较高值。 | [Shield.cs](LostCompound/Items/Equipment/Shield.cs) |
| 29 | 压缩沙瓶 | 不可堆叠 | 全部怪物跳过 2 回合；非 Boss 当前 HP 低于玩家当前 HP 的一半时直接处死。 | [CompressedSandBottle.cs](LostCompound/Items/Consumables/CompressedSandBottle.cs) |
| 30 | 咖啡 | 99 | 普通 15 回合、困难 10 回合，每回合开始基础 STR 随机乘 0.8～1.5，逐次累乘，本局永久保留。装备与环境修正不参与。每回合 5% 跳过行动。再次饮用需确认，当前 HP 减半，首次复饮获得永久「猝死风险」，刷新剩余回合。 | [Coffee.cs](LostCompound/Items/Consumables/Coffee.cs) |
| 31 | 红磷 | 99 | 全部敌人流血 3 持续 2 回合，同时获得盾 3。 | [RedPhosphorus.cs](LostCompound/Items/Consumables/RedPhosphorus.cs) |
| 32 | 金药 | 不可堆叠 | 持续 5 回合，每回合恢复 25 HP，满血时改为最大 HP +2。 | [AdvancedMedicine.cs](LostCompound/Items/Consumables/AdvancedMedicine.cs) |
| 33 | Hyberty 变量 | 不可堆叠 | 饰品栏 DEF +10 加成长防御（额外最多 +30），随最大 HP 获得减伤（最高 50%）；对 Hyberty 普攻额外减伤并干预成长周期。 | [AdvancedEquipment.cs](LostCompound/Items/Equipment/AdvancedEquipment.cs) |
| 34 | 节奏琴弦 | 不可堆叠 | 连续攻击和受伤提高攻击伤害，受伤倍率累计 ×1.1，承担斐波那契机制伤害。 | [AdvancedEquipment.cs](LostCompound/Items/Equipment/AdvancedEquipment.cs) |
| 35 | 罗盘 | 不可堆叠 | 配方 0，背包或饰品栏均揭示当前楼层完整地图；失去最后一个罗盘后恢复迷雾，不改变访问状态。通过 `IMapRevealSource` 提供开图能力。 | [Compass.cs](LostCompound/Items/Equipment/Compass.cs) |
| 36 | 反药 | 99 | 最大 HP -5，当前 HP ×0.8。从下一回合起连续 3 回合普攻伤害增加 (70 + 当前层数)%，再次服用刷新。 | [AdvancedMedicine.cs](LostCompound/Items/Consumables/AdvancedMedicine.cs) |
| 37 | Hyberty 掉落物 | 99 | 高级配方材料。 | [FatalItems.cs](LostCompound/Items/Consumables/FatalItems.cs) |
| 38 | 变量 i | 99 | 选择一组道具，使 ID +1，允许未发现物品，缺失 ID 或创建异常时得到等量 null。 | [FatalItems.cs](LostCompound/Items/Consumables/FatalItems.cs) |
| 39 | 骰子 | 99 | 选择一组道具，变成随机道具，数量减半、至少 1。 | [FatalItems.cs](LostCompound/Items/Consumables/FatalItems.cs) |
| 40 | 循环泵 | 不可堆叠 | 启用后道具堆叠限制 3，胜利按战前快照恢复允许的低阶库存。 | [FatalItems.cs](LostCompound/Items/Consumables/FatalItems.cs) |
| 41 | 布料 | 99 | 合成材料。 | [Cloth.cs](LostCompound/Items/Materials/Cloth.cs) |
| 42 | 神药 | 99 | 每局首次使用永久 STR +1、ATK +5、最大 HP +12；第二次及以后 STR +0.25、最大 HP +12。使用次数标记随存档保留，增加上限时不回复当前生命。 | [AdvancedMedicine.cs](LostCompound/Items/Consumables/AdvancedMedicine.cs) |
| 43 | 电子云 | 不可堆叠 | 初始电子和质子各 3，上限各 30。减伤为 n/30 × 20%（n 为电子数）。正价态每点 +2 ATK，负价态每点 +1 DEF。sp +2n ATK，sp² 每回合 0.6n 盾，sp³ +n DEF。顺式 +0.5n ATK 和 +0.1n STR，反式 +0.5n DEF 并每回合回复 0.3n。dsp³ 每回合消耗一对粒子，以消耗前 n 造成 1.5n 群体穿透。 | [ElectronCloud.cs](LostCompound/Items/Equipment/ElectronCloud.cs) |
| 44 | 硫酸剑 | 99 | 玩笑道具，获得后立即消失并输出反应提示。 | [SulfuricSword.cs](LostCompound/Items/Materials/SulfuricSword.cs) |
| 45 | 镜子 | 不可堆叠 | 一次性交换基础属性、循环背包数量并切换镜面身份。配方 1/2/3 的轮换数量上限分别为 10/3/1，同时受堆叠上限限制。 | [Mirror.cs](LostCompound/Items/Consumables/Mirror.cs) |
| 46 | 未完成鳞甲 | 不可堆叠 | 仅战斗中，加工一次制成鳞甲。 | [ChainArmor.cs](LostCompound/Items/Equipment/ChainArmor.cs) |
| 47 | 鳞甲 | 不可堆叠 | 仅战斗中，使用一次，消耗共 3 件鳞甲制成锁链。 | [ChainArmor.cs](LostCompound/Items/Equipment/ChainArmor.cs) |
| 48 | 锁链 | 不可堆叠 | 三件可合成锁子甲。 | [ChainArmor.cs](LostCompound/Items/Equipment/ChainArmor.cs) |
| 49 | 锁子甲 | 不可堆叠 | DEF +20。盾后伤害立即承受 30%，其余 70% 通过缓伤状态在接下来 4 回合均摊，各次独立叠加。战斗结束清除余量。 | [ChainArmor.cs](LostCompound/Items/Equipment/ChainArmor.cs) |

循环泵战斗胜利后仅恢复基础道具与配方 0、1 库存，配方 2 及以上照常消耗。铂剑（ATK +30，可与其他饰品叠加）为预留设计。

咖啡的「猝死风险」为跨战斗、永久负面 Buff（ID 14），第二次确认饮用后从 0% 开始；之后每次进入战斗先增加 0.5 个百分点，再独立判定一次猝死，最高 5%。触发时玩家直接死亡；风险随存档保留。本局后续饮用继续减半当前生命，已有风险不重置。取消确认不扣道具或行动。

罗盘从 ID 50 迁移到 35，旧档中的除法运算符仍跳过。骰子的原材料成本等价展开为压缩沙瓶 ×2、金药 ×2 与木头 ×20。

## 六、当前完整合成表

以 RecipeBook.All 的顺序和 Tier0Count=13、Tier2Start=23、Tier3Start=32 为准。成本为普通 0 / 困难 2 生命，最后一层额外 2 / 3。

| 序号 | 配方档位 | 产出 | 材料 |
|---:|---:|---|---|
| 1 | 0 | 碳 ×1 | 白磷 ×1 + 木头 ×1 |
| 2 | 0 | 热硫 ×1 | 白磷 ×1 + 木炭 ×1 + 硫磺 ×1 |
| 3 | 0 | 玻璃罐 ×1 | 沙子 ×3 |
| 4 | 0 | 硫酸剑 ×1 | 铁剑 ×1 + 硫酸 ×1 |
| 5 | 0 | 镜子 ×1 | 压缩沙瓶 ×3 + 白磷 ×1 + 玻璃罐 ×1 + 金属 ×2 |
| 6 | 0 | 水瓶 ×1 | 玻璃罐 ×1 |
| 7 | 0 | 布料 ×1 | 木头 ×5 |
| 8 | 0 | 热硫罐 ×1 | 热硫 ×1 + 玻璃罐 ×1 |
| 9 | 0 | 药 ×1 | 红磷 ×1 + 水瓶 ×1 |
| 10 | 0 | 毒气弹 ×1 | 热硫 ×1 + 白磷 ×1 + 玻璃罐 ×1 |
| 11 | 0 | 斗篷 ×1 | 木头 ×3 + 金属 ×1 + 布料 ×1 |
| 12 | 0 | 压缩沙瓶 ×1 | 沙子 ×20 + 玻璃罐 ×1 |
| 13 | 0 | 罗盘 ×1 | 金属 ×3 + 木头 ×1 |
| 14 | 1 | 镐子 ×1 | 金属 ×5 + 木头 ×3 |
| 15 | 1 | 碘片 ×1 | 碘 ×1 + 红磷 ×1 + 水瓶 ×1 |
| 16 | 1 | 金属罐 ×1 | 金属 ×1 + 白磷 ×1 |
| 17 | 1 | 铁剑 ×1 | 木头 ×2 + 金属 ×2 |
| 18 | 1 | 磷化剑 ×1 | 铁剑 ×1 + 白磷 ×2 + 红磷 ×2 |
| 19 | 1 | 盔甲 ×1 | 金属 ×3 + 白磷 ×1 |
| 20 | 1 | 盾 ×1 | 金属 ×3 |
| 21 | 1 | 硫酸 ×1 | 水瓶 ×1 + 热硫 ×1 |
| 22 | 1 | 放射金属罐 ×1 | 放射性矿物 ×2 + 金属罐 ×1 |
| 23 | 1 | 盖革计数器 ×1 | 金属 ×2 + 玻璃罐 ×1 + 硫酸 ×1 |
| 24 | 2 | 万能药 ×1 | 碘片 ×1 + 药 ×1 + 硫磺 ×1 |
| 25 | 2 | 金药 ×1 | 万能药 ×1 + 药 ×2 |
| 26 | 2 | 反药 ×1 | 万能药 ×1 + 碘片 ×1 |
| 27 | 2 | 神药 ×1 | 金药 ×1 + 万能药 ×1 + 药 ×1 + 碘片 ×1 |
| 28 | 2 | Hyberty 变量 ×1 | 放射性矿物 ×5 + 盾 ×1 |
| 29 | 2 | 节奏琴弦 ×1 | 金属 ×5 + 斗篷 ×1 |
| 30 | 2 | 核电池 ×1 | 红磷 ×1 + 玻璃罐 ×1 + 沙子 ×1 + 金属 ×1 + 放射性矿物 ×2 + 硫酸 ×1 |
| 31 | 2 | 未完成鳞甲 ×1 | 金属 ×3 |
| 32 | 2 | 锁子甲 ×1 | 锁链 ×3 |
| 33 | 2 | 电子云 ×1 | 放射性矿物 ×2 + 金属 ×3 + 玻璃罐 ×1 |
| 34 | 3 | 变量 i ×1 | Hyberty 掉落物 ×1 |
| 35 | 3 | 骰子 ×1 | 压缩沙瓶 ×2 + 金药 ×2 + 木头 ×20 |
| 36 | 3 | 循环泵 ×1 | Hyberty 掉落物 ×3 + 金属 ×3 |

消耗放射性矿物或放射金属罐不再附送电子云。背包或饰品栏已有电子云时不可重复合成。补充一对粒子仍需金属 ×1 和硫酸 ×1。

## 七、怪物实现参考

下表摘录怪物类型的基础属性、常量及等级；复杂技能与掉落见源码。属性初始化使用难度或环境时，最终值随运行条件变化。

| 类型 | 当前初值/关键参数（代码摘要） |
|---|---|
| [RadioactiveZombie](LostCompound/Monsters/Elite/RadioactiveZombie.cs) | public override MonsterRank Rank => MonsterRank.Elite;；public const double BaseHp = 90;；public const double BaseDamage = 10;；public const double BaseDef = 5;；public const double DamagePerRadiationStack = 4;；public const int StacksPerHit = 1;；private const int RadiationStackTurns = 9;；Name = "放射僵尸";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef; |
| [Tidecaller](LostCompound/Monsters/Boss/Tidecaller.cs) | public override MonsterRank Rank => MonsterRank.Boss;；public const int AttackDamage = 11;；潮涌水位普通 +2、困难 +3；public const int SurgeHeal = 6;；public const int SurgeEvery = 2;；private const double BaseHp = 70;；private const double BaseDef = 5;；public const int MinLootSand = 0;；public const int MaxLootSand = 0;；Name = "涨潮者";；Hp = BaseHp;；Damage = AttackDamage;；Def = BaseDef; |
| [Piranha](LostCompound/Monsters/Normal/Piranha.cs) | public const double MaxHp = 10;；Name = "食人鱼";；Hp = MaxHp;；Damage = BiteDamage;；Def = 0;；public override MonsterRank Rank => MonsterRank.Normal;；Hp = 0; |
| [Mummy](LostCompound/Monsters/Elite/Mummy.cs) | public override MonsterRank Rank => MonsterRank.Elite;；public const double BaseHp = 100;；public const double BaseDef = 10;；public const double BaseDamage = 3;；public const double AttackChance = 0.5;；public const int VulnerabilityStacks = 50;；public const int MinLootCloth = 2;；public const int MaxLootCloth = 5;；public const int MinLootSand = 5;；public const int MaxLootSand = 10;；Name = "木乃伊";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef; |
| [ArmoredHulk](LostCompound/Monsters/Normal/ArmoredHulk.cs) | private const double BaseHp = 60;；private const double BaseDef = 8;；private const double BaseDamage = 13;；private const double OpeningArmor = 15;；private const double ArmorLossPerHit = 3;；Name = "装甲";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef + OpeningArmor;；public override MonsterRank Rank => MonsterRank.Normal;；Def = Math.Max(0, Def - ArmorLossPerHit); |
| [Dummy](LostCompound/Monsters/Normal/Dummy.cs) | public override MonsterRank Rank => MonsterRank.Normal;；Name = "测试假人";；Hp = 1000; |
| [Camel](LostCompound/Monsters/Elite/Camel.cs) | public const double MaxHp = 50;；public const double BiteDamage = 5;；Name = "穿模骆驼";；Hp = MaxHp;；Damage = BiteDamage;；Def = 0;；public override MonsterRank Rank => MonsterRank.Elite; |
| [SandBurial](LostCompound/Monsters/Boss/SandBurial.cs) | 沙葬者，基础 HP 80，DEF 5，打 12。每第 4 次行动吞噬，详见 §5.3。 |
| [Dragon](LostCompound/Monsters/Boss/Dragon.cs) | public override MonsterRank Rank => MonsterRank.Boss;；private const double ShieldPerTurn = 5;；Damage = 10;；Def = 5;       // 防御力 5；Hp = 80;       // 龙的生命值；Name = "龙"; |
| [Hyberty](LostCompound/Monsters/Boss/Hyberty.cs) | Name = "Hyberty";；Hp = _maxHp;；Damage = hasWindow ? 37 : DifficultyValues.HybertyDuelDamage;；public override MonsterRank Rank => MonsterRank.Boss;|
| [Zombie](LostCompound/Monsters/Normal/Zombie.cs) | public override MonsterRank Rank => MonsterRank.Normal;；Damage = 4;；Def = 0;；Hp = 30;；Name = "僵尸"; |
| [LavaSlime](LostCompound/Monsters/Normal/LavaSlime.cs) | public override MonsterRank Rank => MonsterRank.Normal;；Name = "岩浆怪";；Hp = 30;      // 生命值（设计文档六：30；此前误写为 15、后又被误改成 80，现按文档改回 30）；Damage = 5;      // 攻击力；Def = 5;       // 防御（用于玩家攻击岩浆怪时的减伤） |
| [TwistedPairP1](LostCompound/Monsters/Boss/TwistedPairP1.cs) | public override MonsterRank Rank => MonsterRank.Boss;；Name = "Twisted Pair P1";；Hp = 30;；Damage = 10;；Def = 3; |
| [SecondHandWorm](LostCompound/Monsters/Normal/SecondHandWorm.cs) | public override MonsterRank Rank => MonsterRank.Normal;；public const double BaseHp = 75;；public const double BaseDef = 0;；public const int RadiationSpeedMultiplier = 2;；Name = "秒针虫";；Hp = BaseHp;；Def = BaseDef; |
| [Parasite](LostCompound/Monsters/Normal/Parasite.cs) | private const double BaseHp = 45;；private const double BaseDef = 1;；private const double BaseDamage = 10;；private const int MaxContaminated = 3;；Name = "寄生虫";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef;；public override MonsterRank Rank => MonsterRank.Normal; |
| [TwistedPairState](LostCompound/Monsters/Boss/TwistedPairState.cs) | 见实现 |
| [TwistedPairP2](LostCompound/Monsters/Boss/TwistedPairP2.cs) | public override MonsterRank Rank => MonsterRank.Boss;；Name = "Twisted Pair P2";；Hp = 30;；Damage = 5;；Def = 5; |
| [SulphurMonster](LostCompound/Monsters/Normal/SulphurMonster.cs) | public override MonsterRank Rank => MonsterRank.Normal;；public const double BaseDamage = 5;；public const double HotRoomAttack = 4;；public const double BaseHp = 20;；public const double BaseDef = 2;；public const int BleedStacksPerHit = 1;；public const int BleedTurnsPerHit = 1;；Name = "硫磺怪";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef; |
| [Skeleton](LostCompound/Monsters/Normal/Skeleton.cs) | public override MonsterRank Rank => MonsterRank.Normal;；Name = "骷髅";；Hp = 40;   // 生命值（设计文档 §6.2）；Damage = 7;；每次攻击后伤害 +1，每第 3 次实际行动改为格挡 5 点，格挡时伤害不增长；Def = 1;   // 防御（设计文档 §6.2） |
| [RustedGolem](LostCompound/Monsters/Normal/RustedGolem.cs) | public override MonsterRank Rank => MonsterRank.Normal;；public const double BaseHp = 30;；public const double BaseDef = 5;；public const double BaseDamage = 6;；public const double DefRustPerTurn = 1.0;；锈蚀每次增加 1 层，每层 DEF −1，上限 3 层，重复施加刷新至 3 回合；Name = "锈铁傀儡";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef;；Def = Math.Max(0, Def - DefRustPerTurn); |
| [Sandworm](LostCompound/Monsters/Normal/Sandworm.cs) | public override MonsterRank Rank => MonsterRank.Normal;；public const double BaseHp = 30;；public const double BaseDef = 0;；public const double BaseDamage = 8;；public const double BurrowDamageMultiplier = 1.5;；public const int MinLootSand = 15;；public const int MaxLootSand = 30;；Name = "沙虫";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef; |
| [Leech](LostCompound/Monsters/Normal/Leech.cs) | public override MonsterRank Rank => MonsterRank.Normal;；public const double BaseHp = 10;；public const double MaxHpCap = 200;；public const double BaseDef = 0;；public const double BaseDamage = 5;；public const double AttackChance = 0.7;；不攻击时意图显示 0；Name = "水蛭";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef;；Hp = Math.Min(MaxHpCap, Hp + drain); |
| [ShieldSoldier](LostCompound/Monsters/Normal/ShieldSoldier.cs) | public const double HpPerLayer = 10;；public const double ShieldPerLayer = 4;；Name = "盾兵";；Hp = HpPerLayer;；Def = 0;；public override MonsterRank Rank => MonsterRank.Normal;；Hp = HpPerLayer * _layer; |
| [DiverZombie](LostCompound/Monsters/Elite/DiverZombie.cs) | public const double SelfDeathChance = 0.1;；public const int DecompressionTurns = 3;；public const int AlkalosisTurns = 5;；public const int HypoxiaTurns = 5;；Name = "洞潜僵尸";；Hp = 75;；Damage = 10;；Def = 2;；public override MonsterRank Rank => MonsterRank.Elite;；Hp = 0; |
| [LivingPrism](LostCompound/Monsters/Normal/LivingPrism.cs) | private const double BaseHp = 55;；private const double BaseDef = 3;；private const double BaseDamage = 11;；private const double ReflectRatio = 0.30;；Name = "活棱镜";；Hp = BaseHp;；Damage = BaseDamage;；Def = BaseDef;；public override MonsterRank Rank => MonsterRank.Normal; |

## 八、尚待验证或扩展的内容

- 人工实测可通过 `Play-Record.ps1` 启动最新版并生成本地 JSON Lines 日志，记录时间、楼层、房间、操作、战斗与资源变化；用于评估普通单局 60–90 分钟的目标时长。记录模式保留正常 TUI 和游戏规则。
- 录制文件在 `LostCompound/bin/playtest-logs`，从 `001.jsonl` 开始递增。终端适配器自动创建的隔离存档独立编号。复盘只通过独立脚本 `Review-Play.ps1` 手动执行。无参数查看最新编号，`-List` 列出编号，`-Id 001 -Fight 7` 查看指定记录的第 7 场，`-Path` 可读旧文件。普通启动和游戏菜单没有复盘入口。
- 复盘按每次开局或续局统计，耗时包含等待输入的时间。战斗净掉血为开战 HP 减结束 HP，包含治疗影响。最低记录取开战、回合开始、使用道具后及结束时的采样。用药按使用次数统计。主动防御按实际扣减、自然到期和战斗结束时的剩余量记录，装备盾超出主动盾的部分另计入总盾。旧日志缺少主动防御明细。
- 人工实测（种子 6637506677164777660，普通，11 层）在 8 分 10 秒后于第 2 层沙葬者战失败；共 8 场战斗、53 回合，战斗合计约 2 分 53 秒。死亡前骷髅战耗时 14 回合、损失约 57.5 HP；沙葬者在吞噬回合的菜单提供吞沙、回血护盾及无沙惩罚提示。暂未以未通关记录裁定楼层数或缩短地图。

- 最新环境与换层回血调整尚无完整一周目实战通过的记录。
- 已使用终端适配器跑通普通难度第一层（地图种子 429），当时三场普通战斗后击败龙，余 32 HP，换层回血至满。此后实施的战斗输入优化、负面状态结算顺序、界面动画、罗盘及破窗后续机制已编译，但仍需完整一周目及困难、Fatal 实战复核。
- 普通怪物爆发上限、首回合环境致死保护、核心配方材料保底、连续同类环境限制、冷门饰品强化和后期配方成本提高仍属于待讨论/实施的平衡方案。
- [附魔回归测试](Test-Enchantment.ps1) 覆盖五种效果、材料、存读档、同名剑换位、循环泵和辐射剑，仍需验证困难整局体验。原设计中的技能细节、转化仓及 Meta 各条设定保留在下方，需逐项确认可达路径后再标记为实战完成。

---

# 附录 A：原始设计正文（历史设定与设计意图）

以下保留原 DESIGN.md 第一至十一章，便于查看尚未实现的设定与历史决策。历史段落中的“权威”“已实现”“未实现”以及旧数值均以本文件前八章和当前源码重新判断。

## 一、核心 Meta 叙事

- **Hyberty**：几年前作者代码中遗留的 AI，通过漏洞成为游戏的「底层逻辑」。
- **目标**：无。
- **转折**：他关不掉游戏。开始无限循环，每次打败他后再次切磋。
- **Hard 模式**：打败 Hyberty 后解锁。
- **最终结局**：无（或者打通 fatal 模式）。
- **隐藏设定**：Hyberty 约像你一样爬层了 `9223372036857745807` 次，想找个人玩会。
- **第一次进入**：Hyberty 现身，输入 `127` 获得帮助命令和地图教程。

---

## 二、玩法规则

### 2.1 基础规则

- **地图结构**：ROGUE 地图（二维 `Room` 数组），生成逻辑待定。
- **层数**：开局随机确定 10-12（困难 7-11）张地图。
- **地图尺寸**：7×7 起，前 6 层每两层 +1（7,7,8,8,9,9），第 7 层起每层 +1（10,11,12,13），
  **封顶 13×13**（Hyberty 2026-12-05「封顶即可 因为地图本来就不会填满」）。
  最后一层固定 10×10（放射性区域）。
- **返回上层**：不允许。
- **进入下一层**：击败当前层头目后解锁出口。
- **合成台**：可暂时解锁全部合成表（配方 0/1/2/3）。
- **战斗徒手合成**：可花费 1 回合徒手制作，可多次合成。

### 2.1.1 难度模式（✅ 已实现）

**普通（默认）** / **困难**（一周目通关后解锁，`ProgressUnlocks.HardModeClears = 1`）
/ **fatal**（困难通关后可选，**仅占位未实现**，见 2.3）。

实现要点：

- 代码位置：`Tools/Difficulty.cs`（全局状态）、`Tools/DifficultyValues.cs`（**所有受难度影响的数值的唯一真相源**）。
- 层数：普通 10-12、困难 7-11，**开局摇一次并写进存档**（`SaveData.LastLayer`），读档照抄不重摇。
- 难度也进存档（`SaveData.Difficulty`，存枚举名）；旧档缺字段 → 退回普通。
- 主菜单解锁后才显示「难度」那一行；没解锁时整行不显示。
- 调试：`134` 切难度（只对下一局生效）、`133` 改层数。

**已接通的数值**（其余条目标着「待难度系统」的还没有接）：

| 项 | 普通 | 困难 | 出处 |
|---|---|---|---|
| 伤害 DEF 减免系数 | 0.5 | 1.0 | §7.2 |
| 环境辐射间隔倍率 | ×1.0 | ×0.5 | §5.6 |
| 非环境辐射每次伤害 | 1 | 2 | §7.4 |
| 沙漠采沙数量 | 5 | 3 | §5.3 |
| 熔岩瀑布每回合掉水量 | 5-10 | 15-20 | §5.2 |
| 水位三段概率（涨1/涨2/不变） | 50/10/40 | 40/20/40 | §5.2 |
| 热硫堵出水口回合数 | 3 | 2 | §5.2 |
| 放射性区域矿脉间数 | 3 | 2 | §5.6 |
| 挖矿产出数量 | 3-5 | 1-3 | §5.6 |
| 合成扣血 | 1 | 2 | §5.7 |
| 最后一层每次合成额外扣血 | +2 | +3 | §5.7 |
| 岩浆怪高温免疫 | 30% | 50% | §6 |
| 水蛭吸血比例 | 70% | 100% | §6 |

> **合成扣血走真伤**：用 `Player.TakeMechanicDamage`（不吃 DEF、不吃护盾、不触发斗篷的挨打计数）。
> 不用 `TakeDamageIgnoringDefenseAndShield` —— 那个仍会通知 `IOnDamaged`，割手掌不该算被怪打了一下。

> ⚠️ **非环境辐射无视 DEF 与护盾**（Hyberty 2026-12-05 裁定）。
> 原先走 `TakeDamage` 时，「困难每次 2 点」会被 DEF 5.0 减免掉一半、实际仍掉 1 点 ——
> 难度设定被抵消，而且日志上看不出来。辐射本就不该被护甲挡住；
> 环境辐射直接改 Hp，一直是这个口径，道具辐射没有理由例外。


### 2.2 起点补给

每层首次进入起点，按权重不放回抽取三个方案，只选一次。选择 0 放弃整包，本局基础 STR +0.3。重访、续档均不重复结算。整包放不下时可重新选择。

| 方案 | 物资 | 权重提高至三倍的环境 |
|---|---|---|
| 冶金 | 金属×4、木头×3、白磷×2 | — |
| 医疗 | 药×2、水瓶×2、红磷×2 | 熔岩瀑布 |
| 爆破 | 热硫×2、玻璃罐×2、硫磺×3 | 墓地 |
| 生存 | 斗篷×1、布料×2 | — |
| 炼金 | 碘片×2、硫酸×1、药×1 | 放射地 |
| 赌博 | 咖啡×1、变量 i×1 | 雾都城市 |
| 储备 | 金属、木头、沙子、硫磺、白磷、红磷、木炭中随机抽取四种，各×5 | — |

沙漠单独抽取储沙（沙子×10）、盛装（沙子×4、玻璃罐×1）、解渴（沙子×2、水瓶×1），顺序随机，无高级方案。

最近三局正式死亡或通关的最高层数按时间滚动记录。后两次均严格低于最早一次，下局首层由 Hyberty 留下一件随机物品（核电池、镜子、电子云、咖啡、变量 i 等概率）。领取独立于补给选择，保存退出和调试局不计入。Fatal 两阶段共用本局最高层。

### 2.3 fatal 模式

在困难模式通关后可以选择。

- 开局为普通模式，怪物伤害为 **1.0 倍**。
- 在击败 Hyberty 后开启 Hard 模式，**地图重新生成**。
- 怪物伤害由 **1.3 倍**变为 **1.5 倍**。
- 最终 Hyberty 拥有 **5% 减伤**。

---

## 三、Hyberty Boss 战

### 3.1 基础属性

- **血量公式**：`(玩家进入时血量 × 20 + 7810.8) × 玩家血量与最大血量比`，若此比例低于 `0.4` 则赋值 `0.4`。
- **普通模式**：STR = 5，ATK = 50。
- **Hard 模式**：STR = 0.1 × 玩家当前血量 + 3，ATK = 32。
- **免疫**：所有降低 STR 的 debuff。
- **受伤上限**：单次不超过 `(当前血量 + 最大血量) × 10%`。
  - **例外**：若玩家血量 < 玩家最大血量 20%（困难 10%），则没有该限制。
- **开局效果**：所有堆叠 > 10 的道具变为 10。

### 3.2 技能组（10 个技能 + 1 个被动）

| 编号 | 技能 | 效果 |
|---|---|---|
| 1 | 普攻 | 造成伤害 |
| 2 | 生命扣除 | 扣除玩家当前血量 5%（困难 10%） |
| 3 | 格挡 | +100 盾，跳过自己 2 回合 |
| 4 | 加防 | +10 防御，每战仅 1 次 |
| 5 | 燃烧背包 | 随机移除玩家背包物品 1（困难 2）种；若背包里有沙子，则沙子 count -1 |
| 6 | 流血 DOT | 永久每回合扣 1（困难 2）血，可叠加，上限 7（困难 10）层。 |
| 7 | 三段普攻 | 连续普攻 3 次，每次伤害 = STR × 0.3 |
| 8 | 净化 | 消除自身所有 debuff，恢复 5% 最大血量 |
| 9 | 重新 roll 攻击 | 下次跳过玩家回合 |
| 10 | 处决 | 自身血量 < 30 且轮到自身回合时 → 全部玩家死亡 |

**被动**：每 **5（困难 3）** 回合增加 ATK，**增加大小为斐波那契数列**（1, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89, 144, 233…），**最大 127**。

> ⚠️ 旧版本写的是「每 15（困难 10）回合伤害翻倍，最大倍率 127（1→2→4→8→16→32→64→127）」，
> 已被 Hyberty 2026-12-05 改为上面的「每 5(3) 回合 +斐波那契项」。两者差别很大：
> 翻倍版是**乘**，斐波那契版是**加**，而且触发频率从 15 回合缩到 5 回合。

### 3.3 战斗结束

- **普通模式**：进入对话，解锁困难模式，解锁全局道具转化仓。
- **困难模式**：进入对话，存档解锁所有物品（包括未解锁/跳过的）。

### 3.4 关于转化仓

- **类型**：玩家一个 `long` 存储器。
- **每次打败 Hyberty**：变量 × 1.5。
- **每放入一个道具**：变量 += 30，然后总变量 × 1.005。
- **撑爆条件**：变量 > `2147483647` → Hyberty 再次出现；若通关 fatal 模式，则转化仓变为 `inf` 并解锁最终成就，否则转化仓归零。

---

## 四、地图系统

### 4.1 环境

非矿井层除起点、首领和死路外，普通候选房有 40% 为战斗房、35% 为空房、25% 为未知房（?）。未知房首次进入时揭晓，25% 遭遇战斗、25% 发现宝箱、50% 按当前环境的空房事件或搜刮规则结算。结果由地图种子决定，折返或读档不重掷。

4.1.1 环境：如 LavaWaterfall 的高温、沙漠等等。

**普通模式**：

- 7-13 房间矩阵，击败当前层头目后进第二地图。
- 通关 1/3/5/7 次：可自选下一层地图，随机三选一（一共能选 1,2,3,4 次地图）。

**Hard 模式**：

- 固定只能选两次下层地图。
- 怪物伤害 × 1.3。

### 4.2 合成站（CraftTable）

- 每层最少生成 2（困难 1）个。
- 普通模式：合成无限制。
- **困难模式：合成 -1（困难 2）血。**
- 最后一层：每合成一次扣血 2（困难 3），**与困难模式相叠加**。

### 4.3 魔法台（MagicalTable）

- 困难模式第一次通关解锁。
- 困难模式地图中，5% 概率将任意房间变为魔法房间，每层最多 1 个。

### 4.4 附魔系统（在魔法台使用）

| 附魔 | 材料 | 效果 |
|---|---|---|
| 白磷化 | 3 白磷 | 每次攻击 +1 计数，每回合怪物额外扣血计数次 |
| 放射化 | 1 放射矿 | 携带不受伤，攻击施加辐射病（怪物受伤 ×1.35） |
| 致命节奏 | 5 木头 + 3 金属 | 攻击 +计数，每层伤害 ×1.1（两层 1.2 非 1.21），不攻击清零 |
| 易伤 | 2 金属 | 剑提供的伤害增量翻倍，额外忽略目标 50% 正 DEF |
| 玉碎 | 3 沙子 + 白磷 | 攻击 20 次后剑碎，伤害 ×10 |

---

## 五、各地图机制

### 5.1 熔岩瀑布（LavaWaterfall）— 固定第一层

- **特殊房间**：高温房间，玩家水量消耗额外增加 50%。<br>✅ 已实现（2026-11-01）：**房间级开关** `Room.IsHot`，建图时随机挑约 25% 的房间（每层 4~6 间，起点房除外）标成高温；只有声明了 `Environment.HasHotRooms` 的环境才掷（目前只有熔岩瀑布）。高温房间里：水量消耗 ×1.5、木头 3 场烤成碳、硫磺 3 场烤成热硫。
- **水量值**：每回合降 5-10（困难 15-20），每降 1 点 STR 降一部分，满水量 200。
- **事件 1**：-40 水，获得配方 0 任意材料。
- **事件 2**：空房间，获得水瓶 ×1。
- **每战斗房间**：必掉 1 号道具（硫磺）。

### 5.2 水淹洞穴（FloodedCavern）

- **每场胜利（含首领）**：等概率获得金属 2～4（困难 3～5）或硫磺 1～3（困难 2～4）。另独立判定白磷 ×1，概率 25%（困难 35%），药 ×1，概率 15%（困难 20%）。涨潮者每两次行动潮涌一次，未堵水时水位增加 2（困难 3），回复 6 HP。
- **水位计数**：50%（困难 40%）涨 1，10%（困难 20%）涨 2，40% 不变。
- **15 计数**：全部对象死亡，玩家直接算输。
- **对策**：热硫堵出水口 3（困难 2）回合，堵住后水位不再上涨。
- **额外合成**：热硫 + 水瓶 → 硫酸。

### 5.3 沙漠（Desert） · ✅ 已实现

- 无法获得除沙子以外任何道具。（`LootTables` 的 Desert 分支：宝箱/空房/开局池都只给沙子）
- 怪物不掉落物品。（`Environment.SuppressMonsterLoot` → `Monster.Die` 跳过掉落表）
- **沙葬者**：每第 4 次行动吞噬，意图仍为「吞噬」。每次等概率抽取 4～6（困难 7～9）沙。足量只扣所需数量，回复 5（困难 8）HP，全战最多回复 20，不再加盾。沙不足但非零时扣完，打 6（困难 8），不跳回合。无沙打 12（困难 15），玩家跳过下一回合。
- **采沙**：花费 1 回合获得 5（困难 3）沙子。（战斗菜单第 **6** 项，`Environment.CanDigSand` / `DigSand`）

> Hyberty裁定：采沙入口放在**战斗菜单**（只能战斗中采）；限制范围是**所有来源**都只给沙子。
> 实现见 `MapEnvironment\Environments\Desert.cs`（`SandPerDig` 读 `DifficultyValues.SandPerDig`）。

### 5.4 矿洞（Mine）

- **生成**：最后 5 层内必定生成不少于 2（困难 1）个。
- **进入选项**：花费 50%（困难 70%）当前血量换镐子。
- **结构**：5 个战斗房间，其余为矿道。
- **矿道**：可开采 3-5 个矿物，全类别随机，10% 概率放射矿。

### 5.5 墓地（Cemetery）

- **恐惧值**：初始 20
  - 被攻击 +5（困难 10）
  - 每回合 +2（困难 5）
  - 每次攻击 -5（困难 10）
  - 被格挡 -3（困难 5）→ **旧次数制遗留**：护盾值制下这条应改写为「自身这回合没掉血 -3（困难 5）」；墓地环境未实现，暂不改代码
- **效果**：每 1 点恐惧 **+0.1 STR**。
- **死亡线**：超过 100 角色死亡。
- 白磷概率升高。

### 5.6 放射性区域（RadioactiveArea）— 固定最后一层 · ✅ 已实现

> **辐射的完整设计见 §7.4「辐射系统」**（两个 buff：`EnvRadioactive` / `NonEnvRadioactive`）。
> 本节只描述**环境本身**的行为。
> 代码：`MapEnvironment\Environments\RadioactiveArea.cs` + `Maps\PerlinNoise.cs`。

- **计时器（多线程）**：每格 **5~15 秒**扣 1 血 —— 间隔由**柏林噪声**按房间算出，
  不是固定值（Hyberty 2026-11-22 改掉了原来的「固定 20 秒」）。
  → 这一条就是 §7.4 的 `EnvRadioactive`（环境辐射）**按时间**的那根轴。
- **噪声怎么用**：`noise(col, row, 0.18)` 采样出一个 0~1 的值，先求出**本图实际最值**
  再做线性拉伸到 `[5, 15]`，所以每张 10×10 图必然同时有「最毒一格」和「最安全一格」。
  频率 `0.18` ≈ 5~6 格一个周期（成片的毒气带）；调到 1.0 就退化成逐格随机。
  **每张图的噪声种子由 `SeedForLayer(总种子, 层)` 派生，所以辐射值不存档、读档按种子重算。**
- **战斗时**：timer **不关闭**。
- **空房间**：**不暂停**（Hyberty 2026-11-22 作废原设计「空房间暂停计时」—— 站着就在挨辐射）。
- **换房**：**计时清零**（每格间隔不同，把上一格的进度带过来没意义）。
- **Hard 模式**：地图中始终开启（放射地本来就是「最后一层专属」，不受环境可选的随机影响）。
- **开采**：最少 3 个（困难 2）房间可采 3-5（困难 1-3）个矿物 ——
  矿脉挂在房间上（`Room.HasOreVein`），只落在**空房和战斗房**，挖一次就没了。
  数量直接取文档值（不按房间数取比例：放射地固定 10×10，「20 房 × 0.15」恰好也是 3，
  会把「困难 2」这个下限永远盖住）。
- **地图尺寸**：固定 **10×10**（不吃 `MapSizeForLayer` 的成长公式）。
- **只在第 10 层出**（`EnvironmentCatalog.ForLayer` 里 `layer >= GameProgress.FinalLayer` 只给这一个环境）。

### 5.7 雾都城市（FoggedCity）

雾都专属精英做题蠕虫，普通基础生命 30，困难 20，DEF 5。四种意图等概率：打 10、做题、打 5 并获得 5 点护盾、0。每次做题累加 2 层锐化，两档攻击伤害各提高 4，护盾不变。意图 0 时只显示日志“做题蠕虫他累的昏倒了。”

专属首领崔主任独立判定两次做题蠕虫随从，概率分别为 50%（困难 100%）和 10%（困难 20%），每次命中生成一只。基础生命 150（困难 200），套用首领生命倍率，DEF 为 5 + 0.5 × 当前层数。六种意图等概率：打 10、打 15、处分、防 10、防 15、锐化。每次锐化固定叠加 1 层，两档直接伤害各提高 2 点，与楼层无关。处分本场只生效一次，再次抽到显示 0 并空过。玩家本场受到等效 10 层易伤的增伤，装备结算后的 DEF 乘以 1 − 0.1 × 当前层数，允许负值。

- **工业化**：怪物血量倍率 1。
- **工作压力**：玩家受伤 +10（困难 20）%。
- **双操作**：每回合可操作两次。

雾都的未知房有 25% 战斗、25% 宝箱、50% 城市事件，按地图种子确定，结算后不重复。以下概率以城市事件为分母。

| 事件 | 概率 | 选择与结果 |
|---|---:|---|
| 恒水中学 | 1/2 | 无离开选项。早读失去 10 HP，存活则本局 ATK +3、咖啡 ×1。模考三题，每错一题受 5 点机制伤害，每对一题本局 ATK +1。申请休息触发普通战斗。 |
| 大型无用燃煤机 | 1/3 | 关机或保持运转。关机后本层受环境倍率影响的伤害额外乘 0.90（困难 0.95），总倍率 0.99（困难 1.14）。随环境存档，不叠加。关机后再遇其他机房可拾取金属 ×1。 |
| 末班电车 | 1/6 | 后排休息恢复 15 HP，或拆扶手获得金属 ×2。 |

---

## 六、特色怪物

精英怪抽取权重 0.5，标准普通怪权重 1，食人鱼保留特殊权重。精英入场生命按基础生命 ×（1 + 层数 × 成长率）计算。做题蠕虫普通 10%、困难 5%，其余精英普通 10%、困难 15%。普通怪和首领不套用此倍率。

| 地图 | 怪物 | 类型 | 血量 | 机制 |
|---|---|---|---|---|
| 1 | 岩浆怪 | 普通 | 30 | 免疫 30%（困难 50%）伤害；水瓶可扣当前 70%（困难 50%）血量 · ✅ **已实现**（`Monsters\Normal\LavaSlime.cs`，免疫比例读 `DifficultyValues.LavaSlimeImmunity`；水瓶 50% 待难度系统） |
| 1 | 硫磺怪 | 普通 | 20 | def 2 / atk 5 / str 0，**必定普通攻击**；**在高温房间里**：攻击无视 DEF 与护盾 + 每次攻击挂 1 层 / 1 回合流血；普通房间只是一次普通攻击。掉落 70% 硫磺 ×2。✅ **已实现**（`Monsters\Normal\SulphurMonster.cs`，Hyberty 2026-11-08 定） |
| 2 | 食人鱼 | 普通 | 10 | 无法被攻击，可被 AOE 打；每回合攻击 5（困难 10）；怪物全死则自动死亡 · ✅ **已实现**（Monsters\Normal\Piranha.cs，能力位 ICannotBeTargeted） |
| 2 | 洞潜僵尸 | 精英 | 100 | 每回合 10% 自动死亡；50%（困难 70%）上 4 种 debuff 之一 · ✅ **已实现**（Monsters\Elite\DiverZombie.cs；atk 10 / str 5 / def 2 由Hyberty补全） |
| 3 | 穿模骆驼 | 精英 | 50 | 20%（困难 30%）穿模（跳过玩家回合）；Hard 前两回合必跳过；ATK = 5 · ✅ **已实现**（`Monsters\Elite\Camel.cs`；ATK 5 = 固定伤害；困难 30% / Hard 前两回合待难度系统） |
| 2 | 水蛭 | 普通 | 10（上限 200） | def 0 / atk 5 / str 1；每回合 **70% 攻击 / 30% 不动**；攻击时**吸走玩家实际掉血量的 70%** 回补自己（上限 200，**困难 100%**）。被盾完全挡下则吸不到血。掉落：布料 ×1（权重 1）/ 布料 ×2（权重 0.5）。✅ **已实现**（`Monsters\Normal\Leech.cs`，Hyberty 2026-11-08 定；比例读 `DifficultyValues.LeechDrainRatio`） |
| 3 | 沙虫 | 普通 | 30 | def 0 / atk 8；**开局遁地且一直遁着**：单体攻击打不中（伤害不结算），**只有 AOE**（热硫/毒气弹等，走 `Monster.TakeAoeDamage`）能打；遁地时自身伤害 **×2**（8→16）。**战斗菜单「采沙」不造成伤害**，但会把沙虫**永久翻出来**（此后单体可打、伤害回到 8）。掉落：沙子 15~30。✅ **已实现**（`Monsters\Normal\Sandworm.cs`，Hyberty 2026-11-08 定） |
| 3 | 木乃伊 | 精英 | 100 | def 10 / atk 3 / str 0；**被磷系或火系道具打中**时中「磷灼烧」：每回合 -10 血、3 回合，**期间 DEF 归零**（普通攻击不触发）。每回合掷一次：**50% 普通攻击 / 50% 给自己上 50 层易伤**（易伤：受伤倍率 = 1 + 0.01×层数，50 层 = 1.5 倍，永久）。✅ **已实现**（`Monsters\Elite\Mummy.cs` + `Buffs\Types\{PhosphorusBurn,Vulnerability}.cs`，Hyberty 2026-11-08 定）。掉落：**布料 2~5 + 沙子 5~10**（各摇一次，不是二选一） |
| 通用 | 锈铁傀儡 | 普通 | 30 | **第 2~5 层通用池**（补第 4~5 层只有盾兵的空档）；def 5 / atk 6 / str 0。**双向生锈**：① 每回合自身 DEF −1（最低 0），拖得越久它越脆；② 每次命中给玩家挂/加深**锈蚀**（每层 −1 DEF、3 回合、封顶 5 层）。命中第 n 次挂 n 层 —— 因为全局规则是「层数取最高」，靠反复挂 1 层累不上去。掉落：60% 金属 ×1。✅ **已实现**（`Monsters\Normal\RustedGolem.cs` + `Buffs\Types\Rusted.cs`，助手设计，Hyberty 2026-11-08 采用） |
| 7 | 医生 | 普通 | ?【待定】 | 每回合为全部怪物（除自己）恢复 5%（困难 7%）当前血量 |
| 10 | 秒针虫 | 普通 | 75 | def 0 / **atk 0**；**完全不攻击**。只要它还活着，**环境辐射的间隔减半**（÷2；两只不叠乘，仍 ×2）。掉落：放射性矿物 ×1。设计意图：唯一一只「不打你，却在杀你」的怪 —— 放着不管每轮实际耗时 25 秒就多掉 2~3 血，杀它要 2~3 轮、代价约 5~8 血，逼玩家做「**先杀谁**」的优先级决策（其它怪都是「该打 / 不该打」）。✅ **已实现**（`Monsters\Normal\SecondHandWorm.cs`，Hyberty 2026-11-22 定） |
| 11 | 放射僵尸 | 精英 | 90 | def 5 / atk **10 + 玩家辐照层数 × 5**；每次**命中**给玩家 +1 层 `辐照`（上限 3 层，**战斗结束自动移除**）。玩家每有 1 层，它自己 atk +5 —— 所以第 1 刀 10、第 2 刀 15、第 3 刀 20、之后稳定 25，越拖越疼，逼玩家优先集火。掉落：放射性矿物 2~3 + 金属 1（50%）。与秒针虫同层，两者都不「直接」打你，但拖下去都会致命。✅ **已实现**（`Monsters\Elite\RadioactiveZombie.cs` + `Buffs\Types\RadiationStack.cs`，Hyberty 2026-11-22 定） |
| 6-12 | 装甲 | 普通 | 60 | def **8 + 开局额外 15 = 23** / str 3 / atk 13。机制「拆甲反噬」：每被玩家**攻击命中** 1 次 def −3；def 扣到 0 那一刻立刻反击一次，伤害 = atk × 1.5 ≈ **19**（**不吃玩家 def、不吃盾**，机制伤）；反击后 def 保持 0，**每场仅 1 次**。节奏 23→20→17→14→11→8→5→2→0，正好 8 次命中。掉落：金属 1（权重 3）/ 金属 2（权重 2）/ 布料 1（权重 1）。✅ **已实现**（`Monsters\Normal\ArmoredHulk.cs`，Hyberty 2026-11-22 定） |
| 6-12 | 寄生虫 | 普通 | 45 | def 1 / str 2 / atk 10。机制「背包污染」：**每次命中**随机污染背包里 1 个可堆叠物品（材料 / 消耗品，**不污染武器 / 防具 / 饰品**）；被污染物品**本场战斗不可使用，但可以正常拿去合成**；最多同时污染 3 个；战斗结束自动恢复。它不跳回合，每轮都命中 —— 拖延等于持续失血。掉落：白磷 1（权重 3）/ 布料 1（权重 2）/ 碘 1（权重 1）。✅ **已实现**（`Monsters\Normal\Parasite.cs`，Hyberty 2026-11-22 定） |
| 6-12 | 活棱镜 | 普通 | 55 | def 3 / str 3 / atk 11。机制「伤害反弹」：每次被玩家**攻击命中**，反弹**实际伤害的 30%（向下取整）**；**不吃玩家 def、不吃盾**；**不触发玩家「受伤」判定**（斗篷不计数）；**DOT 不反弹**。掉落：放射性矿物 1（权重 2）/ 金属 1（权重 2）/ 白磷 1（权重 1）。✅ **已实现**（`Monsters\Normal\LivingPrism.cs`，Hyberty 2026-11-22 定） |
| 1-5 | 盾兵 | 普通 | 10 × 当前层数 | def 0 / str 0 / atk 0；**仅在多怪物时出现**；每回合为随机一只怪提供 4 × 当前层数的盾；掉落 1 金属（权重 0.5） · ✅ **已实现**（`Monsters\Normal\ShieldSoldier.cs`） |

> ✅ 上表地图 2 的两只怪都已实现，并已加进 `MobSpawner.FloodedCavernPool`（均 `[1, ∞]`）。
> 水淹洞穴现在出的是 食人鱼 / 洞潜僵尸 + 通用池（按层数过滤）。掉落口径见 §12.5 的占位说明。

**洞潜僵尸的 4 种 debuff**：

1. **减压病**：-1 STR，ATK -2（困难 5）
2. **呼吸性碱中毒**：每回合 -2（困难 3）血
3. **搅乱泥沙**：无法打开背包 1（困难 2）回合
4. **缺氧**：每回合 -0.1 力量，持续 5 回合，结束后恢复

> ### 「类型」列 ↔ 代码里的 `MonsterRank`（枚举对应关系）
>
> 本节表格的**「类型」列**（普通 / 精英）与 **§6.1 的 Boss**，在代码里由
> `Monsters\MonsterRank.cs` 的 **`MonsterRank`** 枚举表达：
>
> | 文档 | 枚举成员 |
> |---|---|
> | 普通 | `MonsterRank.Normal` |
> | 精英 | `MonsterRank.Elite` |
> | §6.1 Boss | `MonsterRank.Boss` |
>
> **为什么用 enum 而不是 `bool IsBoss`**：文档本来就有三档；`bool` 补不出「精英」，
> 加第二个 bool 就会出现「既精英又 Boss」这种表达不出也无人校验的组合。
> 而且判定方要的是「**不是** Boss」（毒气弹 26：`Rank != MonsterRank.Boss`），
> 将来还会有「只对精英生效」的效果 —— 都是「按档位筛选」，enum 天然合适。
> 档位与「哪种怪」（`MonsterType`）正交，故不塞进 `MonsterType`。
>
> **各怪物当前的档位（代码里已有的 7 只）** —— 每只都在自己的类里覆写 `Rank`
> （`Monster.Rank` 是 **abstract**：新怪漏声明会**编译不过**，而不是静默按普通怪处理）：
>
> | 怪物 | 代码类 | 档位 | 依据 |
> |---|---|---|---|
> | 岩浆怪 | `LavaSlime` | 普通 | §6 表「岩浆怪 \| 普通」 |
> | 僵尸 | `Zombie` | 普通 | §6.2「普通怪物（只在第 1-3 层出现）」里的僵尸（30 血）；⚠️ 见下方保留意见 |
> | 骷髅 | `Skeleton` | 普通 | §6.2「普通怪物（只在第 1-3 层出现）」 |
> | 测试假人 | `Dummy` | 普通 | 调试/训练怪，§6 表未列 |
> | 龙 | `Dragon` | **Boss** | 写在 §6.1 Boss 一节；⚠️ 见下方保留意见 |
> | 作孽双子 P1 | `TwistedPairP1` | **Boss** | §6.1 Boss 一节 |
> | 作孽双子 P2 | `TwistedPairP2` | **Boss** | §6.1 Boss 一节 |
>
> **⚠️ 两处保留意见（等复核）**：
> 1. **龙**：§6.1 的节标题是「Boss」，但正文没有逐字再写一遍「龙是 Boss」；Hyberty裁定里对这一只
>    也留了问号（「Dragon 是精英还是 Boss?」）。本次按「§6.1 就是 Boss 节」判为 **Boss**。
>    若判为精英，改 `Dragon.Rank` 一行即可。
> 2. **僵尸**：§6 表里标「精英」的是**洞潜僵尸**（100 血、10% 自动死亡、上 4 种 debuff），
>    而 §12.4 已记着「代码里的 `Zombie` 是 30 血，与文档的洞潜僵尸不是同一只」——
>    本类的 30 血对上的是 §6.2 那只普通僵尸，故判为 **普通**。
>    若Hyberty认为代码里的 `Zombie` 就当洞潜僵尸用，改 `Zombie.Rank` 一行即可。
>
> **文档里点名但代码还没做的怪物**：医生（普通）—— 实现时在各自类里覆写 `Rank` 即可。

### 6.1 Boss

**1. Dragon 龙** — `hp 80`，`def 5`

龙每次行动随机选择打 10、连续打 3 点三次或给自己 5 点护盾。第 1～3 层按常规首领规则生成随从。

**第 4 层起，龙与[龙骑士](LostCompound/Monsters/Boss/DragonKnight.cs)同场。** 熔岩瀑布、墓地和矿洞原本生成龙的首领房改为固定双体，不再抽取其他随从。二者均为首领，各自应用一次首领生命倍率。两者都死亡才算胜利，按一次首领胜利结算，保留龙的掉落和双怪额外材料。

| 龙骑士 | 普通 | 困难 |
|---|---:|---:|
| 初始生命 | 龙初始生命 × 1.4 | 龙初始生命 × 1.5 |
| DEF | 8 | 10 |
| 治疗量 | 龙当前生命的 10% | 龙当前生命的 20% |

按实际行动循环执行：打 5 → 打 15 → 自身护盾 10 → 治疗龙（不超过初始生命）→ 打 20。跳过行动时不推进循环。龙死亡后骑士立即失去全部 DEF，三次攻击降至 2.5、7.5、10。护盾不变，治疗回合改为哀悼。骑士先死时龙维持原有行动。

**2. Twisted Pair 作孽双子**

**P1** — `hp 30`，`def 3`

1. 造成 10 点伤害
2. 造成 5 回合 3 伤害 dot
3. 玩家跳过一回合

**P2** — `hp 30`，`def 5`

1. 造成 5 点伤害
2. 造成 1 点伤害 5 次
3. 给所有怪物加 1 点格挡；若任意一个怪物有格挡，则跳过
4. 造成 5 伤害；若 P2 没有攻击，则 P1 再行动一回合，至多额外行动一次

### 6.2 普通怪物（只在第 1-3 层出现）

**掉落物规范：数量 + 名称 + 权重**

**僵尸** — `hp 30`，`def 0`，出现层数：第 1-3 层（区间 `[1, 3]`，两端都含）
掉落物：木炭 / 木头 / 布料（70% 掉 1 件，权重 木头 5 / 布料 3 / 木炭 2）
> ⚠️ **概率是占位，待Hyberty定** —— Hyberty只裁定了「掉木炭 / 木头 / 布料」，没给概率；
> 上面的 70% 与三个权重是本次实现时替Hyberty暂定的（期望 0.7 件/只）。

**骷髅** — `hp 40`，`def 1`，`str 2`，`atk 10`，出现层数：第 1-3 层（区间 `[1, 3]`，两端都含）
掉落物：`1 木头 ×3`、`2 木头 ×2`、`3 白磷 ×2`、`2 白磷 ×3`、`1 金属 ×1`、`1 碘 ×1`
掉 1-2 个（每次击杀抽 1 或 2 次、各 50%；每次按上表权重抽一项，总权重 12）

**盾兵** — `hp 10 × 当前层数`，`def 0`，`str 0`，`atk 0`，出现层数：第 1-5 层（区间 `[1, 5]`）
- **仅在多怪物时出现**：场上只有它自己时不出。
- 每回合为**随机一只其它怪**（不含自己）提供 `4 × 当前层数` 的盾；每场最多一只盾兵。
- 掉落物：1 金属（权重 0.5）。

> **三条口径（Hyberty已裁定）**：
> ① 掉落里的「1 铁」= **金属（ID 9）** —— 项目里没有「铁」这个道具；
> ② 给盾时**不包括自己**（只给场上的其它怪）；
> ③ **每只盾兵各自独立触发**：场上两只盾兵 = 每回合两次给盾（两个独立对象各给一次，
>    目标可以随机到同一只怪，于是那只怪一回合吃到两份盾）。
>
> ✅ **已实现**：`Monsters\Normal\ShieldSoldier.cs`。
> 层数通过 `Monster.OnSpawn(layer)` 注入（`MobSpawner.SpawnOne` 在 `Create()` 后调用）；
> **层数系统还没做，调用方恒传 1**，所以今天它就是「10 血 / 每回合 5 盾」。
> 「仅在多怪物时出现」由 `MobSpawner.SpawnMany` 保证：单只场次把盾兵从候选里过滤掉，
> 另有一道 `is ShieldSoldier` 的重抽兜底。
> **todo**：此部分已经实现一半，具体参考源代码。

普通战斗按当前层数抽取初始怪物数量。第 1 层首场普通战固定单怪，整层普通战最多两只。首领战双怪和三怪的概率分别减半，其余概率归单怪，首领占一个名额。崔主任仅按雾都专属规则生成随从，Hyberty 固定单独出场，第 4 层起的龙固定与龙骑士同场。

| 层数 | 单怪 | 双怪 | 三怪 |
|---|---:|---:|---:|
| 1–2 | 85% | 15% | 0% |
| 3–4 | 65% | 35% | 0% |
| 5–6 | 45% | 50% | 5% |
| 7–8 | 30% | 55% | 15% |
| 9–10 | 20% | 55% | 25% |
| 11 及以上 | 15% | 50% | 35% |

通用池和环境池合并后按层数过滤、按权重抽取。盾兵、穿模骆驼、食人鱼、涨潮者、沙葬者各最多一只。只抽一名普通怪时排除盾兵和食人鱼。候选为空时放宽层数限制，保留组合限制。

- 普通战与首领战胜利时，按开战数量每多一只怪额外抽一次材料，每次等概率获得木头、金属、布料、木炭或硫磺一件。逃离不发奖。
- 宝箱在原有掉落外有 15% 概率追加普通饰品。每局每击败三位首领，可从随机三件不同的普通饰品里选一件。进度随存档保存。
- 普通饰品池使用可放入饰品栏的罗盘、盖革计数器、铁剑、盾、斗篷。奖励优先装入空饰品栏，栏满时按常规背包规则领取。高级饰品不进入奖励池。

---

## 七、战斗数值系统

### 7.1 盾

- 每层抵消一点伤害。
- **先计算 DEF，后计算盾**；有盾先扣盾，盾扣完扣血。
- 每回合刷新装备盾。主动防御的剩余护盾可保留至下一回合结束。

> **实现细节（以代码为准，补充说明本节）**：
>
> - 护盾是一个数值（`double`），语义 = 「额外的血量」。
> - 结算顺序的**理由**：反过来的话盾会被防御白吃一部分 —— 打来 10 点、DEF = 5、盾 = 20 时，
>   先吃盾会吃掉满 10 点，剩下再被 DEF 夹到最低 1，等于白丢 9 点盾；先 DEF 则盾按最终伤害
>   1:1 抵扣，数值直观、可预期。
> - **受伤管线的实际顺序**（`Player.TakeDamage`）：`DEF 减免 → 装备减伤 → 吃盾 → 扣血`；
>   **扣血之后**再通知一遍装备「真的受伤了」（`IOnDamaged`）—— 那一步只收事件、不改数值，
>   被盾完全挡下（一点血没掉）的一跳不通知。
>   中间那一步是 `IDamageReduction`（斗篷 20% 免伤）：它和 DEF 一样属于「算最终伤害」，
>   所以必须排在盾之前 —— 「盾按最终伤害 1:1 抵扣」这条口径不变，**「DEF 先于盾」本身没有改动**。
>   普通模式受到 4 点攻击时，5 DEF 受上限约束减免 2 点，斗篷再减免 20%，剩余 1.6 点由护盾抵扣。
>   多件减伤按**连乘**叠加（`Π(1 - ratio)`）：相加会让 5 件斗篷 = 100% 无敌，连乘永远到不了 100%。
>
> #### 斗篷「受伤」的判定口径（Hyberty已认可，代码为准）
>
> `IOnDamaged` 只在 `Player.TakeDamage` 的**扣血分支**里发出，所以口径一句话即可概括：
> **「血真的掉了，才算一次受伤。」**
>
> | 情形 | 是否计数 | 原因 |
> |---|---|---|
> | 盾吃掉一部分、血还是掉了 | ✅ 算 1 次 | 走到了扣血分支 |
> | 没盾，直接掉血 | ✅ 算 1 次 | 走到了扣血分支 |
> | 盾**完全**挡下、一点血没掉 | ❌ 不算 | 停在吃盾那一步，不进入扣血分支 |
>
> 配套的三条口径：
>
> - **不看伤害大小**：打 0.8 点和打 50 点都只算 **1** 次 —— 计的是「事件次数」，不是累计伤害量。
>   （斗篷更早那版「累计吸收 20 点 DOT」才是按量计，已按Hyberty新裁定废弃，见 §12.1 / §12.5。）
> - **跨战斗累计**：计数存在**斗篷实例自己身上**，换层、进出战斗都不清零 ——
>   它的语义是**耐久**（「受伤 50 次后破损」），不是「本场挨了几下」。
>   实例随道具走：计满 50 次后由 `IChangeable` 把斗篷移出背包 / 饰品栏。
> - **水淹洞穴判负不算受伤**：那是 `p.Hp = 0` 的直接赋值，**不经过 `TakeDamage`**，
>   因此不发 `IOnDamaged`，也就不会磨损斗篷。判负是「判负」，不是「受伤」。
>
> ⚠️ 本节只描述**已有代码的行为，代码本身没有改动** —— 不要为了「对齐文档」去动
> `Cloak.cs` / `Player.TakeDamage` 里 `IOnDamaged` 的触发位置。
>
> - 玩家回合开始时，保留尚未过期的主动防御余量，再与装备护盾取较高值。
> - **各来源的护盾数值（代码中的实际取值）**：
>
> | 来源 | 数值 |
> |---|---|
> | 玩家「2.防御」行动 | 5 + DEF × 0.3 × 当前层数 |
> | 盾(28) 防具被动 | 每回合 3 点 |
> | 红磷(31) | 3 点 |
> | 僵尸「格挡」行动 | **+5 盾** |
> | 龙「蜷起身躯」 | 5 点 |
> | 作孽双子 P2 技能 3 | **双子各 +5 盾** |
>
> - **变更记录**：原 7.1 是「格挡：每层免疫一次伤害，每免疫一次计数 -1」的**次数制** ——
>   1 点格挡能完全免疫一次任意大的伤害（连 999 点也全免）。
>   **Hyberty裁定：太超模，整体删除，改为护盾值制。**
>   `Player.Block` / `Monster.Block` 已删除，替换为 `double Shield`，加盾统一走 `AddShield(double)`。

### 7.2 DEF 公式

- 系数 k 在普通模式为 0.5，困难为 1。
- 玩家受击先计算 `max(1, 来伤 - k × DEF, 来伤 × 0.5)`。DEF 最多抵消一半来伤，接着结算装备与环境倍率，最后扣除护盾。无视 DEF 与护盾的伤害维持原规则。
- 怪物受击仍为 `max(1, 来伤 - k × DEF)`。Hyberty 的特殊反伤规则保持不变。

### 7.3 ATK 公式

- `基础ATK = 2 + STR × √ATK`
- **STR 基础 = 3，ATK = 20**。
- STR 很难加。

> **实现状态（已对齐）**：代码中 `Player.BaseStr = 3`、`Player.BaseAtk = 20`，
> 攻击力 = `2 + 3 × √20 = 15.42`（满水量）。水量枯竭时 STR 降到 1.0，攻击力 `6.47`（-58%）。
>
> **属性机制（代码形状，供实现参照）**：`Str` / `Atk` / `Def` 都是**派生值** ——
> 由 `Player.RecomputeStats()` 统一重算：`基础值 + 环境修正 + buff 修正 + 装备加成`。
> `Shield` / `Hp` 是**资源**，不参与重算。基础值走 `BaseStr/BaseAtk/BaseDef/BaseHp`
> （可成长，`GrowBaseXxx` 是「永久强化」的唯一入口）。

### 7.4 辐射系统（Radiation）

> **实现状态：✅ 已完成（2026-11-22）**。两个 buff 都落地了：
> 环境辐射写进 `MapEnvironment\Environments\RadioactiveArea.cs`（后台线程按秒计时），
> 道具辐射是 `Buffs\Types\NonEnvRadioactive.cs`（按回合、各来源各记一本账）。
> 本节末尾的**两个前提**（秒钟 + Boss 死亡回调）当时缺，现在都补齐了 ——
> 秒钟是 `RadioactiveArea` 的后台线程，Boss 回调是 `Environment.OnBossDefeated`。

**辐射由两个 buff 组成，不是一个。** 拆开而不是合成一个，是因为三处差异都发生在同一对概念上：

| 差异 | `EnvRadioactive`（环境辐射） | `NonEnvRadioactive`（非环境辐射） |
|---|---|---|
| **来源** | 环境（放射性区域 §5.6） | 道具（放射性矿物 11 / 放射金属罐 18） |
| **结算轴** | **时间**（秒） | **回合** |
| **能否被挡** | 碘片(15) 挡 3 次；放射金属罐(18) **挡不住** | 放射金属罐(18) 在饰品栏时**屏蔽**它 |

只要还想保留「环境辐射按秒扣、道具辐射按回合扣、且只有后者能被装备屏蔽」这三条，
就必须是两个 buff —— 一个 buff 装不下「两套结算轴 + 两套移除条件 + 两套屏蔽规则」。

> **实现上的偏差（写清楚免得后来者找不到）**：`EnvRadioactive` 这个名字**没有对应的 Buff 子类**。
> 环境辐射走的是环境对象自己的后台线程（`RadioactiveArea.ClockLoop`），
> 扣血入口是 `Player.ApplyRadiationDamage`（**不走** `TakeDamage`，因为那条路会打日志、
> 而线程里不能碰控制台）。所以「两个 buff」在代码里是「一个环境 + 一个 Buff」。

#### buff 1：`EnvRadioactive`（环境辐射）

| 项 | 值 |
|---|---|
| **驱动** | **按时间** —— 每 **5~15 秒**扣 1 血，**每个房间一个值**（柏林噪声，见 §5.6） |
| **时长** | **本层永久** |
| **移除** | **击杀 Boss 后失效**（`Environment.OnBossDefeated` → 间隔归 0） |
| **来源** | 放射性区域（§5.6）的环境本身 |

- 战斗时计时**不关**；**空房间也照常计时**（Hyberty 2026-11-22 作废旧设计「空房间暂停」—— 现实里站着就在挨辐射）。
- 换房间时**计时清零**（每间房的间隔不同，把上一间的进度带过来没意义）。
- 盖革计数器(25)：**有它才在状态栏显示秒数**（背包或饰品栏都算「身上有仪器」）；
  **戴在饰品栏**时额外把间隔 **×1.25**（只乘一次，不可堆叠）。
- 碘片(15)：每次扣血前先问碘片，有耐久就挡掉这一次并扣 1 点耐久（3 次用完）。
- Hard 模式：地图中**始终开启**，间隔再 **×0.5**（`DifficultyValues.RadiationIntervalMultiplier`）。
- 它是**环境给的**，不随道具增减（盖革那 1.25 倍是唯一例外）。

#### buff 2：`NonEnvRadioactive`（非环境辐射）

| 项 | 值 |
|---|---|
| **驱动** | **按回合** —— 每隔 **`Source.Interval` 回合**扣血；**普通每次 1 点，困难每次 2 点**（**困难影响的是【伤害量】，不是间隔**） |
| **时长** | **只要道具在身上就永久**（`Buff.Permanent`，`survivesBattleEnd: true`） |
| **移除** | **道具离身时移除**（`IsExpired => _sources.Count == 0`）；或戴上放射金属罐时清空 |
| **来源** | 放射性矿物(11)、放射金属罐(18) |
| **叠加规则** | **同一来源叠伤害**（数量 × 单件伤害）；**不同来源各记一条账**（见下） |

- ⚠️ **`Stacks` 在本 buff 里只用于显示/调试**（取最短的那条间隔），
  真正计时在 `Source.TurnsLeft`。原来的「`Stacks` = 回合间隔」设计在「各记一本账」
  之后装不下两个不同间隔了 —— **不要再用它当间隔或强度**。
  （旧设计的提醒仍然成立且值得记住：这个 buff 的间隔**越小越疼**，与流血那种「越大越疼」相反。）
- 取值来源（**间隔**与**每次伤害**是两个独立的量，都来自道具）：
  放射性矿物(11) → 间隔 **5**、每次 **1** 血；放射金属罐(18) → 间隔 **10**、每次 **2** 血。
  数量只在**每次伤害**上相乘（`2 个罐 = 每 10 回合 4 点`），间隔不变。
  经 `Player.TakeDamage` 逐点结算（一次扣 1 点、扣 N 次），因为 `Calculator.ApplyDefense`
  最低会取 1，一次扣 N 点会被 DEF 白吃。
- **「名字」的来历**：Hyberty原话在此处被截断（只留下「noradio...」），并明确授权自行定名。
  本设计取 **`NonEnvRadioactive`** —— 与 `EnvRadioactive` **成对命名**，
  一眼能看出是「**非**环境的辐射（道具引起的），环境那种不算」。
  若将来改名，必须**两个 buff 一起改**，保持这对名字对称。
- ✅ **「叠伤害」已澄清，与合并规则不再冲突**（本条曾记为一条风险）：`Player.AddBuff` 对**同类**
  （按运行时类型）会走 `Buff.MergeFrom` 合并成一个对象，所以「道具 2 个 = 挂 2 个 buff」这种
  **「叠个数」原本是做不到的** —— 那时只能覆写 `MergeFrom` 才能勉强表达。
  **Hyberty已裁定改成「叠伤害」**：新的辐射来源只是把**每次扣血的量**加进去，**一个 buff 对象就够**，
  走的正是 `MergeFrom` 既有的同类合并语义 —— **不需要覆写 `MergeFrom`，也不要动 `AddBuff` 的通用合并规则。**
- ✅ **已裁定（Hyberty 2026-11-22，实现阶段）→ 选「各来源各记一本账」**：
  两种来源同时在身上时**不合并**，每个辐射源自己有一条账、自己计时，
  到自己的间隔就扣自己那一次的血。`NonEnvRadioactive` 内部用一张
  `List<Source>` 表（每项记 `ItemId` / `Interval` / `Damage` / `TurnsLeft`）。
  - **代价（写清楚免得后来者当成 bug）**：11 和 18 同时在身上时，
    一个回合里**可能扣两次**（两条账同时到点，例如第 10 / 20 / 30… 回合）。
    这是「不合并」的字面含义 —— 两个不同的辐射源各算各的。
  - **`Stacks` 的地位**：因为各来源间隔不同，一个 `Stacks` 已经装不下，
    它现在**只用于显示/调试**（取最短的那个间隔），真正计时在 `Source.TurnsLeft` 里。
  - **偏离说明**：这一条**推翻了上面「一个 buff 对象就够」的合并设计**。
    原因正是原文档写的那句：11 与 18 的间隔不同，「合并后取谁的间隔」没有唯一解。
    与其发明一个规则，不如让两个来源各算各的。
- ✅ **同类道具按数量叠伤害**（Hyberty 2026-11-22 同一轮追加）：
  同一来源的多个道具**不再各占一条账**，而是合并进同一条并把 `Damage` 累加。
  - `2 个放射金属罐` → **每 10 回合扣 2×2 = 4**
  - `3 块放射性矿物` → **每 5 回合扣 1×3 = 3**
  - **叠的是「每次扣多少」，间隔不变**（不会扣得更勤）。
  - 这正是上面「叠伤害」的本意 —— 作用域从「所有来源」缩小到了「同一来源」。
- ⚠️ **实现备注（已解决）**：`Buff` 基类的「数位不够」问题最终**不需要动基类** ——
  各来源各记一本账之后，「间隔」和「每次伤害」都是 `Source` 的字段，
  `Buff.Stacks` 退化成纯显示值，基类一行没改。

#### 它解释了 §9 里的这三条（交叉引用）

| §9 条目 | 原文 | 与本节的关系 |
|---|---|---|
| **11 放射性矿物** | 背包时每 5 回合扣 1（困难 2）血，可叠加 | 挂 `NonEnvRadioactive`：间隔 **5**、每次 **1 血（困难 2 血）**；<br>「可叠加」= **同数量叠伤害**（3 块矿 = 每 5 回合 3 点） |
| **18 放射金属罐** | 继承 11，重写为 10 回合掉 2；饰品栏时【屏蔽非环境辐射伤害】 | 挂 `NonEnvRadioactive`：间隔 **10**、每次 **2 血**；<br>它屏蔽的**只是 `NonEnvRadioactive`**，**不屏蔽 `EnvRadioactive`**（所以站在放射性区域里，它救不了你）。<br>⚠️ 这两个数**自洽**（11 与 18 的平均伤害相同：1/5 = 2/10 = 0.2 血每回合），但 18 是「**间隔加倍 + 每次伤害加倍**」换来的等量伤害 —— 所以**不能只看间隔判强弱** |
| **25 盖革计数器** | 永久增加所有辐射计数 5 点，不可堆叠 | **Hyberty 2026-11-22 改口径**：不是 +5 秒，而是把间隔 **×1.25**（10 s → 8 s，更快挨打）。<br>另加一条：**没有它就看不到辐射间隔**（状态栏只显示「测不出间隔」）。<br>「不可堆叠」= 同一时间只乘一次 |

#### 实现前提（✅ 两样都已补齐，2026-11-22）

1. ~~**一个计时器（多线程）**~~ —— ✅ 已有：`RadioactiveArea.ClockLoop` 后台线程（100ms 一跳，
   按真实秒累加，到点用 `Player.ApplyRadiationDamage` 扣血并把播报塞进线程安全队列，
   主线程的 `OnScreenRefresh` 再排进信息框）。
2. ~~**一个「Boss 已死」的回调**~~ —— ✅ 已有：`Environment.OnBossDefeated(Player)`，
   `BossRoom` 在战斗胜利后调用；`RadioactiveArea` 收到后把间隔归 0 并存
   `radiationBossDefeated = 1`。

⚠️ **仍然守着的那条纪律**：不要把按时间的东西改成「每回合扣血」凑近似 ——
那会把「按时间」悄悄改成「按回合」，而盖革计数器改的正是秒数，两者会一起错。

---

## 八、道具系统

### 8.1 存储方式

- **背包**：ArrayList（在 Player 中）。
- **锁定类型**：Enum（ItemType）。
- **初始容量**：15。
- **容量成长**：第 2 次通关 +3（→18），第 4 次 +4（→22）。

### 8.2 饰品

- **类型**：`Accessories[]`
- **初始**：5 格。
- **成长**：每通关 +1，上限 15。
- **可放入的内容（已裁定，方案 B）**：**任何「被动物件」都能放** —— 武器、防具、饰品都算，
  不限文档类型列写着「饰品」的那几个。饰品栏本质上是**额外 5 个专门放被动物件的格子**。
  材料、消耗品这类没有被动效果的仍然放不进去。

> **实现状态**：`Player.Accessories`（List）、`AccessorySlots`（初始 5，上限 15）、
> `GrowAccessorySlots()`、`EquipAccessory(i)`、`UnequipAccessory(i)`、`ShowAccessories()`，
> 战斗菜单第 **5** 项为「饰品栏」。
> 被动加成合并计算：`RecomputeStats()` 与 `ResetShieldForTurn()` 都遍历背包 + 饰品栏。
>
> **注意**：文档类型列是「饰品」但**效果依赖辐射系统**的那批（放射金属罐 18、盖革计数器 25、
> Hyberty 变量 33）**尚未实现**，等放射性区域做出来再加。
> **斗篷(27) 已完整实现**：+5 DEF（`IEquippable`）、20% 免伤（`IDamageReduction`）、
> 受伤 **50 次**后破损消失（`IOnDamaged` 按次数记账 + `IChangeable` 移除）——
> 三条效果各走一条通道，互不牵动，见 12.1。

---

## 九、完整道具表

> ### ⚠️ 数量默认规则（通用，适用于本章所有配方表）
>
> **材料没写数量的，一律按 × 1 计。** 例：「白磷 + 木头」= 白磷 × 1 + 木头 × 1。
> 写了数字的按写的来 —— 如布料 = 木头 × 5、斗篷 = 木头 × 3 + 金属 × 1 + 布料 × 1、
> 压缩沙瓶 = 沙子 × 20 + 玻璃罐 × 1、玻璃罐 = 沙子 × 3。
>
> 代码侧同一口径：`Player.AddDefaultRecipes()` / `AddTier1Recipes()` 里，
> 凡文档没写数量的配方材料都是 1。
> 因此下表中「⚠️ 数量待确认」一律不再需要 —— 该标记的存在只是因为当时没有这条规则。

> ### 合成表总览（实现状态速查）
>
> 配方散在下面四张表里，这里给一份**能一眼看全**的总表。
> 「已实现」= 代码里真的能合出来；「未实现」= 道具都还不存在。
>
> **配方 0 —— 开局自动解锁（12 条，全部已实现）**
>
> | 产物 | 材料 | 状态 |
> |---|---|---|
> | 热硫 | 白磷 × 1 + 木炭 × 1 + 硫磺 × 1 | ✅ |
> | 碳 | 白磷 × 1 + 木头 × 1 | ✅ |
> | 玻璃罐 | 沙子 × 3 | ✅ |
> | 水瓶 | 玻璃罐 × 1 | ✅ |
> | 布料 | 木头 × 5 | ✅ |
> | 热硫罐 | 热硫 × 1 + 玻璃罐 × 1 | ✅ |
> | 毒气弹 | 热硫 × 1 + 白磷 × 1 + 玻璃罐 × 1 | ✅ |
> | 斗篷 | 木头 × 3 + 金属 × 1 + 布料 × 1 | ✅ |
> | 压缩沙瓶 | 沙子 × 20 + 玻璃罐 × 1 | ✅ |
> | 药 | 红磷 × 1 + 水瓶 × 1 | ✅ |
> | 硫酸剑 | 铁剑 × 1 + 硫酸 × 1 | ✅ |
> | 镜子 | 压缩沙瓶 × 5 + 白磷 × 1 + 玻璃罐 × 1 + 金属 × 2 | ✅ |
>
> **变更记录（药）**：本条材料原文只写「磷 + 水瓶」，而项目里同时存在 **白磷(5)** 与 **红磷(31)**，
> 一度被当成歧义而阻塞。**Hyberty裁定：这里的「磷」= 红磷(31)**，配方已按此接上。
>
> **配方 1 —— 第 2 次通关解锁**
>
> | 产物 | 材料 |
> |---|---|
> | 镐子 | 金属 × 5 + 木头 × 3 |
> | 碘片 | 碘 × 1 + 红磷 × 1 + 水瓶 × 1 |
> | 金属罐 | 金属 × 1 + 白磷 × 1 |
> | 铁剑 | 木头 × 2 + 金属 × 2 |
> | 磷化剑 | 铁剑 × 1 + 白磷 × 2 + 红磷 × 2 |
> | 盔甲 | 金属 × 3 + 白磷 × 1 |
> | 盾 | 金属 × 3 |
> | 硫酸 | 水瓶 × 1 + 热硫 × 1 |
> | 放射金属罐 | 放射性矿物 × 2 + 金属罐 × 1 |
>
> **配方 2 / 配方 3 —— 未实现（0 条）**
>
> 当前解锁方式见正文第二章。

### 配方 0

| ID | 名称 | 类型 | 堆叠 | 获取/合成 | 效果 |
|---|---|---|---|---|---|
| 1 | 硫磺 | 材料 | 99 | 熔岩瀑布事件高概率 | 高温房间 3 回合 → 热硫；**使用**（仅战斗内）：随机削掉自身**一个负面状态**的剩余回合 −2（无可削状态时不消耗）|
| 2 | 木头 | 材料 | 99 | 普通怪物高概率，全图少量 | 高温战斗 3 回合 / 白磷 → 碳 |
| 3 | 碳 | 材料 | 99 | 白磷 + 木头 | 可点燃；点燃后清除背包 debuff |
| 4 | 热硫 | 消耗品 | 99 | 白磷 + 碳 + 硫磺 | 背包 3 回合消失，跨战斗重置；丢出爆炸跳过 1 个敌人 1 回合 + AOE 20 伤害 |
| 5 | 白磷 | 消耗品 | 99 | 普通怪物中概率 / Mine 概率 | 投掷：3 回合 DOT 30（困难 20）+ 全体溅射 10（困难 7） |
| 6 | 沙子 | 材料 | 99 | 沙漠每房间 | 灭火（如 Hyberty 技能 5） |
| 7 | 玻璃罐 | 容器 | 10 | 沙子 × 3 | 基础收容单元 |
| 8 | 水瓶 | 消耗品 | 10 | 1 玻璃罐制作 | 恢复 5 点血 + AOE 1 伤害；在 LavaWaterfall 时：回满水量 |
| 9 | 金属 | 材料 | 99 | — | 消耗 +1 DEF，最高 +10 DEF |
| 11 | 放射性矿物 | 材料 | 99 | Mine / 放射性区域开采 | 背包时每 5 回合扣 1（困难 2）血，可叠加 → **`NonEnvRadioactive`，见 §7.4** |
| 14 | 碘 | 材料 | 99 | — | 原材料 |
| 19 | 热硫罐 | 容器 | 10 | 热硫 + 玻璃罐 | 继承 4，重写：消失 → 不消失 |
| 20 | 药 | 消耗品 | 5 | 红磷 + 水瓶 | +5 最大生命 +15 血；一板可服 3 次，每次耐久 -1，服完 3 次扣掉一板 |
| 26 | 毒气弹 | 消耗品 | 10 | 热硫 + 白磷 + 玻璃罐 | 1（困难 2）回合 AOE 流血 25（困难 20）+ 自伤 1（困难 2），10% 对非 boss 敌人造成 `int.MAX_VALUE` 伤害 |
| 27 | 斗篷 | 饰品 | 1 | 3 木头 + 金属 + 布料（合成，配方 0） | +5 DEF，20% 免伤，受伤 **50 次**后破损消失（**按次数，不按点数**） |
| 29 | 压缩沙瓶 | 消耗品 | 1 | 20 沙子 + 玻璃罐 | 跳过 2 回合并且击杀血量 < 玩家血量 × 0.5 的怪物 |
| 30 | 咖啡 | 消耗品 | 1 | 城市空房间 70%（困难 50%） | 基础 STR 逐回合永久累乘，复饮规则见上方道具表。 |
| 31 | 红磷 | 消耗品 | 99 | Mine | 烟雾 2 回合：全体怪物流血 10（困难 7）+ 50%（困难 40%）概率给玩家加 5 盾 |
| 37 | hyberty 掉落物 | 材料 | 99 | 不可合成 | Hyberty 死亡后掉落 5-20 个 |
| 41 | 布料 | 材料 | 99 | 5 木头合成 | 原材料 |
| 44 | 硫酸剑 | 材料 | 99 | 铁剑 + 硫酸 合成 | 获得后**立刻消失**（提示：你的剑变成氢气飞走了，你不会获得硫酸剑的） · ✅ 已实现（`Items\Materials\SulfuricSword.cs`） |
| 45 | 镜子 | 消耗品 | 1 | 5 压缩沙瓶 + 白磷 × 1 + 玻璃罐 × 1 + 2 金属（合成） | 使用后做两件事：① **Base 属性两组对换** —— STR↔ATK、DEF↔HP（换完若当前 Hp 超过新的 BaseHp 就夹到上限）；② **背包道具数量轮换** —— 先把镜子自己从背包移除，再让第 n 个道具的数量变成第 n+1 个的数量、最后一个接回第一个（0→1→2→…→末→0，按**记录下来的位置**轮）。<br>**朝向/名字**：提示「你照了照镜子 你现在变成了左旋/右旋-玩家名！」；第一次随机（各 1/2），**之后与上次相反**（「若已经变为左旋则固定打印右旋」）；且玩家的**本局显示名**真的变成「左旋-名字」/「右旋-名字」，状态栏跟着显示。朝向**只属于这一局**（进 save，不进 profile），死亡/开新局清空。 · ✅ 已实现（`Items\Consumables\Mirror.cs` + `Player.NextMirrorSide` / `RunDisplayName`） |

### 配方 1

| ID | 名称 | 类型 | 堆叠 | 合成 | 效果 |
|---|---|---|---|---|---|
| 10 | 硫酸 | 消耗品 | 10 | 水瓶 + 热硫 | FloodedCavern 开采金属矿；放射性区域开采放射矿 |
| 12 | 镐子 | 工具 | 1 | 5 金属 + 3 木头 | 20 耐久：逃离(1) / 采掘(2) / 打破二叉树（直接损坏，地图重置） |
| 15 | 碘片 | 消耗品 | 5 | 碘 + 红磷 + 水瓶 | 3 耐久，每次 -1；免疫 3 次辐射扣血 → **辐射扣血的来源与结算见 §7.4（两个辐射 buff）** |
| 17 | 金属罐 | 容器 | 10 | 金属 + 白磷 | — |
| 18 | 放射金属罐 | 饰品 | 10 | 2 放射矿 + 金属罐 | 继承 11 重写（10 回合掉 2），饰品栏时屏蔽**非环境**辐射伤害 → **屏蔽的只是 `NonEnvRadioactive`，不屏蔽 `EnvRadioactive`，见 §7.4** |
| 21 | 铁剑 | 武器 | 1 | 2 木头 + 2 金属 | 背包 +7 ATK |
| 22 | 磷化剑 | 武器 | 1 | 铁剑 + 2 白磷 + 2 红磷 | 背包 +15 ATK，攻击挂 1 流血 |
| 24 | 盔甲 | 防具 | 1 | 3 金属 + 1 白磷 | 背包 +10 DEF |
| 28 | 盾 | 防具 | 1 | 3 金属 | 每次格挡 +5 |

### 配方 2

| ID | 名称 | 类型 | 堆叠 | 合成 | 效果 |
|---|---|---|---|---|---|
| 13 | 核电池 | 被动+主动 | 1 | 红磷 + 玻璃罐 + 沙子 + 金属 + 2 放射矿 + 硫酸 | STR +2；防 STR 降低；挡死 1 次 → 物品消失 + 5 回合每回合 -1 血；每回合 0.03%（困难 0.1%）炸膛（→1 血）；使用：5 回合无敌 + 之后 15 层辐射；没电时金属 + 硫酸充电 |
| 16 | 万能药 | 消耗品 | 5 | 碘片 + 药 + 硫 | 3 耐久，跳回合；+0.5 STR +10 ATK +10 最大生命（仅第一次使用）；满血；减 5 层流血 |
| 23 | 辐射剑 | 武器 | 1 | — | 饰品栏 +20 ATK +3 STR；每 2（困难 1）回合掉 1 血 |
| 25 | 盖革计数器 | 饰品 | 1 | 2 金属 + 硫酸 | 永久增加所有辐射计数 5 点，不可堆叠。eg：辐射 20s 扣血 → 25s 扣血 → **改的是 `EnvRadioactive` 的秒数，见 §7.4** |
| 32 | 金药 | 消耗品 | 1 | 万能药 + 2 药 | 耐久 1；10 回合每回合 +50 血；满血时恢复 → +5 最大生命上限 |
| 33 | Hyberty 变量 | 饰品 | 1 | 5 放射性金属 + 盾 + 困难模式 | 获得 10 DEF，5% 伤害减免；每击杀一个怪物获得 1 DEF；每 3 个回合获得 1 DEF；每有 10 点额外血量获得 1% 伤害减免，最大到 50%。特殊（Hyberty 战时）：10% 免疫伤害；Hyberty 伤害翻倍变为 7 回合一次，伤害变为原本的 60% |
| 34 | 节奏琴弦 | 武器 | 1 | 5 金属 + 斗篷 + 困难模式 | 在当前战斗且连续攻击时：每次攻击伤害变为 1.2x；每次受伤伤害变为 1.1x；每回合自己受真伤：斐波那契数列 / 2（不参加扣血运算）。若有回合不攻击，则计数清零 |
| 35 | 除法运算符 | 消耗 | 99 | 1 压缩沙瓶 + 1 金药 + 10 木头 | 当前房间全部非 boss 怪物血量变为当前血量的 1/2 |
| 36 | 反药 | 消耗 | 99 | 1 万能药 + 碘片 | 1 耐久；使用后生命上限 -5，血量 -20%，之后伤害变为原本的 5 倍 + 剩余血量 / 100 |
| 42 | 神药（godpotion 而非 godmedicine） | 消耗 | 99 | 金药 + 万能药 + 药 + 碘片 | 1 耐久；在当前战斗获得所有增益 buff；STR 永久 +3，ATK 永久 +10；最大生命 +15；恢复 30 |
| 43 | 电子云（elecloud） | 饰品 | 1 | 辐射物品消耗后获得 | 第二次获得自动移除。可产生对象**电子 electron**：完成战斗时怪物掉落一个质子和一个电子 / 用金属 + 硫酸合成（你从氢气中抓了一个氢原子）。每个电子提供 **2% 减伤**；可在饰品栏发生**杂化**（规则见下表） |

**43 电子云的杂化规则**（电子数为 `n`）：

| 杂化 | 效果 |
|---|---|
| `sp` | 获得 n/2 级力量（⚠️ 代码里「力量」已改名为**锐化**，且效果是 +ATK；见 §12.5） |
| `sp²` | 每回合提供 n 点盾 |
| `sp³` | +n/2 DEF |
| `dsp²` | 第一次选择变**顺**-(玩家名)，第二次变**反**-(玩家名)。<br>**顺式**：记录切换时血量，若当前血量低于切换血量的 2/3 则变为反式；获得 n 点 atk、增加 n/5 点 str。<br>**反式**：切换到反式时 3 回合不能切换杂化方式；获得 n 点 def、每回合恢复 2n 点血 |
| `dsp³` 及更多键 | 获得放射性 AOE 5n 点穿透伤害 |

可在饰品栏选择丢弃电子或质子（永久丢失，战斗结束后按质子数补齐）。

**价态（Hyberty补充）**：**价态 = 质子数 − 电子数**（正 = 质子多，负 = 电子多）
- 呈**正 x 价**时（质子数 − 电子数 = +x）：获得 **x 层「锐化」**（`Sharpen`，每层 +2 ATK）。
  ⚠️ 「锋利」是「锐化」的**同义词**（Hyberty裁定），代码里只有 `Buffs/Types/Sharpen.cs` 这一个 buff。
- 呈**负 y 价**时（质子数 − 电子数 = −y）：加 **y 点 DEF**。
- 0 价：两者都不给。

> 🚧 **43 电子云的实现阻塞**（不只是「没写代码」）：
> 1. **获取条件「辐射物品消耗后获得」** —— 辐射系统（§7.4）没做，也就没有「辐射物品被消耗」这个事件；
> 2. **质子 / 电子作为可丢弃对象** —— 需要饰品栏支持「非道具的计数型资源」与丢弃界面；
> 3. **杂化界面** —— 需要在饰品栏里选杂化方式（sp / sp² / sp³ / dsp² / dsp³…），并按电子数 n 生效；
> 4. **穿透伤害**（`dsp³` 的 5n）—— 伤害管线里没有「穿透」这个位（现有只有 DEF 减免 / 减伤 / 护盾）。
### 配方 3

| ID | 名称 | 类型 | 堆叠 | 合成 | 效果 |
|---|---|---|---|---|---|
| 38 | 变量 i | 消耗 | 99 | fatal 模式下使用 1 hyberty 掉落物合成 | 使背包指定一组道具的编号 n 变为 n+1 |
| 39 | 骰子 | 消耗 | 99 | 2 除法运算符 | 指定背包一组道具变为已有随机道具并使其数量变为 max(原count/2, 1) |
| -1 | "null" | 消耗 | inf | 当出现未知 id 道具后获得（addItemByid）或在 fatal 模式通过 hard Hyberty 后获得 | 使用后随机以下数值：更改玩家血量（0-maxHp）/ 更改怪物血量（0-500）/ 更改背包道具数量（0-count）/ 更改玩家 atk（0-100）/ 更改玩家 str（0-10）/ 更改玩家 def（0-10）/ 更改玩家格挡（0-5）/ 立即判定一次回合（结算 DOT 等等） |
| 40 | 循环泵 | 消耗 | 1 | 3 hyberty 掉落物 + 3 金属 | 你的所有物品堆叠数最大到 3，多余的会删除，但是每次战斗结束会将背包恢复至战斗之前的状态 |

### 配方 2 / 3 的补充条目（锁甲线，46-49）

| ID | 名称 | 类型 | 堆叠 | 合成 | 效果 |
|---|---|---|---|---|---|
| 46 | 半成品鳞甲 | 材料 | 1 | 3 金属 | 名称显示为「未完成鳞甲(count)」；**在背包里使用一次 count +1**；count 到 3 时变成 **47 鳞甲** |
| 47 | 鳞甲 | 材料 | 1 | — | 同 46：在背包里使用 3 次后变成 **48 锁链** |
| 48 | 锁链 | 材料 | 1 | — | 由鳞甲使用 3 次得到，是 49 的材料 |
| 49 | 锁子甲 | 饰品 | 1 | 3 锁链 | **DEF +20**；**每回合恢复 5 点血** |

> **获取链（只起于 46，不能直接合）**：3 金属 → 46 半成品鳞甲 →（使用 3 次）→ 47 鳞甲 →（使用 3 次）→ 48 锁链 →（3 个）→ 49 锁子甲。
> 也就是说做一件锁子甲要 **3 金属 × 3 次使用 × 3 个 = 9 个鳞甲**、共 **27 个金属**，是刻意做长的一条链。
> ⚠️ 目前 **46-49 全部未实现**（不在 `ItemIds` / `ItemFactory` / `RecipeBook` 里）。

---

## 十、进度解锁

| 通关次数 | 解锁内容 |
|---|---|
| 第 1 次死亡 | 合成表 + 配方 0 |
| 第 1 次通关 | 可自选下一层地图 |
| 第 2 次通关 | 解锁配方 1，背包容量 +3（→18），自带 2 个玻璃罐 |
| 第 3 次通关 | 可自选下一层地图 |
| 第 4 次通关 | 背包容量 +4（→22），自带 1 个玻璃罐 |
| 第 5 次通关 | 解锁配方 2，可自选 |
| 第 7 次通关 | 可自选下一层地图 |
| 第 9 次通关 | 初始 DEF +10 |
| 第 10 次通关 | 初始生命值 +20 |
| fatal 通关 | 解锁配方 3 |
| 打过 Hyberty | 进入 train 战斗，10 回合后自动退出，怪物只有 Dummy，记录总伤害并在结束后打印历史最高值 |

> **「可自选下一层地图」的口径（Hyberty裁定，方案 A）**：
> 第 1 / 3 / 5 / 7 次通关各解锁 **+1 层**，从**第 2 层**开始数，且**每局重新享有**：
>
> | 累计通关 | 可自选 | 具体哪几层 | 其余层 |
> |---|---|---|---|
> | 1 次 | 1 层 | 第 2 层 | 随机 |
> | 3 次 | 2 层 | 第 2、3 层 | 随机 |
> | 5 次 | 3 层 | 第 2、3、4 层 | 随机 |
> | 7 次 | 4 层 | 第 2、3、4、5 层 | 随机 |
>
> 换层时弹菜单（清单来自 `EnvironmentCatalog`，**0 = 随机**；输入流结束也按随机）。
> 判定实现见 `ProgressUnlocks.CanSelfSelectLayer(layer)` —— 它是
> 「层号 ≤ 解锁层数 + 1」的**纯函数**，不存「剩余自选次数」，所以读档前后不会不一致。

---

## 十一、明确歧义的解释

1. 玩家死亡后仍可在地图移动。
2. 解决。
3. 解决。
4. 解决。
5. 解决。
6. 死亡后重新开始时，进度保留（背包及饰品上限、配方解锁、转化仓）。
7. **镜子(45) 的三处（已裁定，2026-10-31）**：
   - **「左旋/右旋」只是文案 + 名字** —— 数值效果完全相同（两组对换没有方向）。
     但**朝向会交替**：第一次随机（各 1/2），之后每次与上次相反
     （Hyberty原话「下次再使用镜子，若已经变为左旋则固定打印右旋」）。
     朝向还会改变玩家的**本局显示名**（「左旋-张三」/「右旋-张三」），状态栏一并显示；
     **只属于这一局**（进 save、不进 profile；死亡或开新局清空）。
     实现：`Player.NextMirrorSide()` / `Player.RunDisplayName`。
   - **数量超过堆叠上限就夹到上限** —— 非堆叠道具（`MaxStack` = 1）因此仍是 1，
     「`Count` 恒为 1」的不变量不会被破坏（`Player.RotateInventoryCounts`）。
     ⚠️ **超出的部分是「吞掉」的，这是刻意设计（Hyberty 2026-10-31 明确）**：
     例：背包 `木头x5 / 沙子x3 / 玻璃罐x2 / 斗篷x1`，轮换后
     `木头←3、沙子←2、玻璃罐←1、斗篷←木头5→夹到1`，总量从 11 变 7，
     木头那 5 个里的 4 个被斗篷的「上限 1」吃掉。
     所以镜子是**会丢东西**的道具，丢多少取决于背包顺序和谁的上限低 ——
     **不要在以后把它当 bug 修掉**（曾用探针验证「镜子+存读档刷物品」，
     结论是刷不出来、只会变少）。
   - **玩家名来自 profile**（新档案文件，不是 save）—— 见 §12.1 的「档案」一条；
     开局第一次运行时问一次名字，回车 / EOF 用「玩家」，之后不再问。
8. **硫磺(1) 的两条规则（已裁定，2026-11-01）**：
   - **能使用**（仅战斗内）：随机削掉自身**一个负面状态**的剩余回合 −2，削到 0 即移除；
     身上没有可削的负面状态时**不消耗**（白扣一个硫磺只会让人不敢用）；
     只抽「负面的、非永久的」—— 判定走 `Buff.IsDebuff` 能力位，不在道具里 `is` 具体 buff 类；
     随机抽一个（Hyberty原话「随机 debuff 的 turn −2」），所以它不能当万能解药。
   - **高温房间 3 回合 → 热硫**（§9 行 1 早就写了，2026-11-01 才实现）：
     逐字照抄木头那套 —— 判的是**当前房间** `Room.IsHot`（高温是房间级的），
     倒计时只在这样的环境里推进（按战斗场次，与木头同口径），推进到 0 整叠变热硫，倒计时进存档。

> **⚠️ 原文提醒（本次更新时发现，待Hyberty确认）**：
> - 第 6 条在Hyberty提供的新版里**被截断**，此处沿用旧文档的完整写法。
> - 第 2 条的旧文档原文是「**再次进入 FIGHT 和 BOSS 房间会重新战斗**」，
>   第 5 条的旧文档原文是「**Hyberty 技能 5「背包物品 -1(2)」是减堆叠数量**」。
>   新版把这两条改成了「解决」 —— 若「解决」指的是别的结论，请改回或补充说明。
> - **⚠️ 第 1、2 条与当前代码相反**（代码里死亡即整局结束、战斗房间打完不重打），
>   已记入 12.4 待裁定。

---

