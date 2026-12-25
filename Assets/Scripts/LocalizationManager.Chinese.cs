using System.Collections.Generic;

// Simplified Chinese (简体中文) — every key the other languages register,
// in one table, so adding or correcting a Chinese line never means
// touching the seven-language rows in LocalizationManager.cs.
//
// Terms follow one glossary throughout: 艾瑟加德 (Aethelgard), 埃利亚斯
// (Elias), 图腾 (totem), 叠层 (Stack), 告示板 (Notice Board), 兵营
// (Barracks), 佣兵 / 民兵 / 游侠 / 骑士 (mercenaries), 钻石 (diamonds).
// Armour names are composed in ArmorNaming, not here.
//
// The glyphs come from Noto Sans SC — see CjkFontFallback.
public static partial class LocalizationManager
{
    private static void Zh(string key, string zh)
    {
        Set(s_zh, "zh", key, zh);
    }

    private static void SeedChinese()
    {
        Zh("(Elite)", "（精英）");
        Zh("(Sturdy)", "（坚固）");
        Zh("+0.3 HP / Sec", "+0.3 生命/秒");
        Zh("+0.3 HP/sec", "+0.3 生命/秒");
        Zh("+0.5 Pickup Range", "+0.5 拾取范围");
        Zh("+0.5 Speed", "+0.5 移动速度");
        Zh("+10 Max HP", "+10 最大生命值");
        Zh("+100 MAX CAPACITY", "+100 容量上限");
        Zh("+1000 MAX CAPACITY", "+1000 容量上限");
        Zh("+11 FOOD/MIN", "+11 食物/分钟");
        Zh("+11% WEAPON DMG", "+11% 武器伤害");
        Zh("+12 LOGS/MIN", "+12 木材/分钟");
        Zh("+125 MAX CAPACITY", "+125 容量上限");
        Zh("+1250 MAX CAPACITY", "+1250 容量上限");
        Zh("+15 Atk Speed", "+15 攻击速度");
        Zh("+15% Thorns", "+15% 荆棘");
        Zh("+15% WEAPON DMG", "+15% 武器伤害");
        Zh("+15% XP Gain", "+15% 经验获取");
        Zh("+18 FOOD/MIN", "+18 食物/分钟");
        Zh("+19 LOGS/MIN", "+19 木材/分钟");
        Zh("+2 FOOD/MIN", "+2 食物/分钟");
        Zh("+2% WEAPON DMG", "+2% 武器伤害");
        Zh("+20% Diamond Gain", "+20% 钻石获取");
        Zh("+220 MAX CAPACITY", "+220 容量上限");
        Zh("+25 FOOD/MIN", "+25 食物/分钟");
        Zh("+25% Crit Damage", "+25% 暴击伤害");
        Zh("+275 MAX CAPACITY", "+275 容量上限");
        Zh("+3 HP per Kill", "每次击杀 +3 生命");
        Zh("+3% Radius", "+3% 作用半径");
        Zh("+31 LOGS/MIN", "+31 木材/分钟");
        Zh("+400 MAX CAPACITY", "+400 容量上限");
        Zh("+5 Damage", "+5 伤害");
        Zh("+5% Crit Chance", "+5% 暴击率");
        Zh("+5% Damage Resist", "+5% 伤害减免");
        Zh("+5% Dodge", "+5% 闪避");
        Zh("+5% Lifesteal", "+5% 吸血");
        Zh("+5% Speed", "+5% 移动速度");
        Zh("+5% WEAPON DMG", "+5% 武器伤害");
        Zh("+50 LOGS/MIN", "+50 木材/分钟");
        Zh("+500 MAX CAPACITY", "+500 容量上限");
        Zh("+6 FOOD/MIN", "+6 食物/分钟");
        Zh("+6 LOGS/MIN", "+6 木材/分钟");
        Zh("+600 MAX CAPACITY", "+600 容量上限");
        Zh("+750 MAX CAPACITY", "+750 容量上限");
        Zh("+8% WEAPON DMG", "+8% 武器伤害");
        Zh("+Army cap, Ambush & Siege tactics", "+兵力上限，解锁伏击与围攻战术");
        Zh("...We lit the Watchfires. Not for warmth. But so the dead see the flames... and remember they were once afraid of it. Take up your weapon. Find the totems. Free their names. Let this tide break... against your wrath.",
           "……我们点燃了守望之火。不是为了取暖，而是要让亡者看见火光……让他们记起，自己也曾畏惧过它。拿起你的武器。找到图腾。让他们的名字重获自由。让这股狂潮……在你的怒火前粉碎。");
        Zh("3D Models & Environment", "3D 模型与场景");
        Zh("<b>Drag</b> to pan, scroll to zoom. Click an available region to see rewards and deploy when ready.",
           "<b>拖动</b>平移地图，滚轮缩放。点击可进攻的区域查看奖励，准备就绪后即可派遣。");
        Zh("<b>Drag</b> to pan. <b>Scroll</b> to zoom. Click any unlocked region to see rewards and deploy. Each capture opens its neighbors.",
           "<b>拖动</b>平移地图，<b>滚轮</b>缩放。点击任意已解锁区域即可查看奖励并派遣。每占领一个区域，都会解锁与之相邻的区域。");
        Zh("<b>Hollow Siege:</b> \\nThe Kingdom Of Aethelgard", "<b>Hollow Siege：</b> \\n艾瑟加德王国");
        Zh("<b>WASD</b> to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.",
           "<b>WASD</b> 移动，鼠标控制视角。按住 <b>SHIFT</b> 冲刺，闪过敌人的攻击。");
        Zh("<b>WASD</b> to move. Mouse to look. Hold <b>SHIFT</b> to dash through danger — i-frames during the dash.",
           "<b>WASD</b> 移动，鼠标控制视角。按住 <b>SHIFT</b> 冲刺穿越险境——冲刺期间拥有无敌帧。");
        Zh("A barracks trains and dispatches mercenary companies to distant regions.",
           "兵营负责训练佣兵小队，并将其派往远方的区域。");
        Zh("A barracks trains and dispatches mercenary companies to distant regions. Upgrade to unlock stronger unit tiers and battle tactics.",
           "兵营负责训练佣兵小队，并将其派往远方的区域。升级后可解锁更高阶的兵种与战术。");
        Zh("A broken bridge heavily guarded by corrupted scavengers. A great source of basic materials.",
           "一座断桥，由腐化的拾荒者重兵把守。是获取基础材料的好去处。");
        Zh("A cluster surfaced near the old shrine. Strip it before the mist returns.",
           "旧神龛附近冒出了一片晶簇。趁迷雾重临之前，把它采个干净。");
        Zh("A dangerous mountain road. You'll need decent armor and a sharp blade to survive the swarm.",
           "一条凶险的山路。想在汹涌的敌群中活下来，你需要像样的护甲和一把利刃。");
        Zh("A dark staircase leading into the depths of the earth. Claustrophobic combat awaits.",
           "一道通往地底深处的幽暗阶梯。逼仄压抑的战斗正等着你。");
        Zh("A flooded military camp. Movement is slightly impaired, and enemies hit harder.",
           "一座被水淹没的军营。移动略受阻碍，敌人下手也更重。");
        Zh("A forest burned down by dragon fire centuries ago. Resources are scarce but valuable.",
           "数百年前被龙焰焚毁的森林。资源稀少，但价值不菲。");
        Zh("A knight's chestplate, fluted in the old style of the capital.", "骑士的胸甲，按王都旧式锻出凹槽纹饰。");
        Zh("A massive graveyard of fallen knights. Their rusted armor makes them tougher to kill.",
           "一片埋葬阵亡骑士的巨大墓地。锈蚀的盔甲让他们更难被击杀。");
        Zh("A motherlode under the chapel. Strip it bare before the wardens wake.",
           "礼拜堂下藏着一条主矿脉。趁守卫苏醒之前，把它挖得一干二净。");
        Zh("A quiet lodge for skilled trackers. Provides fresh meat and pelts to keep the camp fed and warm.",
           "老练猎手栖身的僻静小屋。提供新鲜的肉和毛皮，让营地吃得饱、穿得暖。");
        Zh("A reinforced cellar to keep your camp's resources safe from the harsh weather and scavengers.",
           "经过加固的地窖，保护营地资源免受恶劣天气和拾荒者的侵害。");
        Zh("A roaring hearth for crafting tools and weapons. Attracts skilled metalworkers to your camp.",
           "炉火熊熊，用于打造工具与武器。能吸引技艺精湛的铁匠来到你的营地。");
        Zh("A sellsword's chestplate, repainted twice over a different sigil each campaign.",
           "佣兵的胸甲，每次出征都改涂一枚不同的纹章，已经重漆过两遍。");
        Zh("A staggered boss can be executed with F. A short cinematic + free kill. Do it whenever the prompt appears.",
           "首领陷入失衡时，可按 F 进行处决：一段简短动画 + 直接击杀。只要出现提示，就立刻处决。");
        Zh("A sturdy hut for the camp's woodcutters. Ensures a steady supply of timber from the dark woods.",
           "营地伐木工的坚固小屋。确保从幽暗森林中源源不断地获得木材。");
        Zh("A well-fed warrior fights better. A steady supply of food from your territories is vital for expanding your influence.",
           "吃饱的战士才打得好仗。领地稳定的食物供应，对扩张你的势力至关重要。");
        Zh("ACCESSIBILITY", "辅助功能");
        Zh("ACHIEVEMENT UNLOCKED", "成就已解锁");
        Zh("ACHIEVEMENTS", "成就");
        Zh("ACHIEVEMENT_UNLOCKED", "成就已解锁：{0}");
        Zh("ACH_ALL_REGIONS", "艾瑟加德之王");
        Zh("ACH_BOSS_SLAIN", "碎骨者");
        Zh("ACH_DIAMOND_HOARDER", "囤积者之眼");
        Zh("ACH_FIRST_BLOOD", "第一滴血");
        Zh("ACH_FIRST_REGION", "征服者");
        Zh("ACH_FIVE_REGIONS", "收复者");
        Zh("ACH_LEVEL_10", "老兵");
        Zh("ACH_LEVEL_25", "王国英雄");
        Zh("ACH_NG_PLUS", "永恒轮回");
        Zh("ACH_PERFECT_DODGE_10", "御风者");
        Zh("ACH_SCROLLS_5", "博学者");
        Zh("ACH_SCROLLS_ALL", "艾瑟加德史官");
        Zh("ALTAR_FATE_ALMS_BODY", "一半的供奉回到了你手中。  +{0}");
        Zh("ALTAR_FATE_ALMS_TITLE", "施舍");
        Zh("ALTAR_FATE_AMBUSH_BODY", "有什么东西一直在石中等待。");
        Zh("ALTAR_FATE_AMBUSH_TITLE", "陷阱");
        Zh("ALTAR_FATE_CURSE_BODY", "你的双腿如灌铅般沉重，持续 {0} 秒。");
        Zh("ALTAR_FATE_CURSE_TITLE", "污秽缠身");
        Zh("ALTAR_FATE_GIFT_BODY", "选择一种力量。");
        Zh("ALTAR_FATE_GIFT_TITLE", "远古之赐");
        Zh("ALTAR_FATE_MAGNET_BODY", "整片区域都向你涌来。");
        Zh("ALTAR_FATE_MAGNET_TITLE", "异象");
        Zh("ALTAR_FATE_MOCKERY_BODY", "只有白骨与灰烬，别无他物。");
        Zh("ALTAR_FATE_MOCKERY_TITLE", "众神讥笑");
        Zh("ALTAR_FATE_PROMPT", "[E] 向祭坛献上 {0} 颗钻石");
        Zh("ALTAR_FATE_TOO_POOR", "祭坛需要 {0} 颗钻石");
        Zh("ALTAR_FATE_WRATH_BODY", "伤害翻倍，持续 {0} 秒。");
        Zh("ALTAR_FATE_WRATH_TITLE", "君王之怒");
        Zh("AN ALLY JOINS THE FIGHT!", "盟友加入战斗！");
        Zh("APPLY", "应用");
        Zh("APPLY & CLOSE", "应用并关闭");
        Zh("AREA LOCKED", "区域未解锁");
        Zh("ARMOR SLOTS", "护甲槽位");
        Zh("ARMOR UPGRADE", "护甲强化");
        Zh("ARMY DEPLOYMENT", "部队派遣");
        Zh("ATK", "攻击");
        Zh("ATK SPEED", "攻击速度");
        Zh("AUDIO", "音频");
        Zh("Abyssal", "深渊");
        Zh("Abyssal Descent", "深渊之降");
        Zh("Abyssal belt. Its clasp is shaped as something old, and never quite still.",
           "深渊腰带。带扣铸成某种古老之物的模样，从未真正静止过。");
        Zh("Abyssal boots. The wearer's footprints, faint at first, deepen over miles. Why is unknown.",
           "深渊靴子。穿戴者的脚印起初很浅，走得越远便越深。原因无人知晓。");
        Zh("Abyssal chestplate. It does not rust. It does not warm. It does not breathe with the wearer.",
           "深渊胸甲。它不会生锈，不会变暖，也不会随穿戴者一同呼吸。");
        Zh("Abyssal gauntlets. The grip closes a heartbeat after the wearer wills it.",
           "深渊护手。穿戴者心念一动，它总要迟上一次心跳才会握紧。");
        Zh("Abyssal leggings. Cold metal that takes no scratch and casts the wrong shadow.",
           "深渊护腿。冰冷的金属不留一丝划痕，投下的影子却不对劲。");
        Zh("Accept", "接受");
        Zh("Achievement Unlocked", "成就已解锁");
        Zh("Achievements", "成就");
        Zh("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it — the next totem unlocks afterward.",
           "激活图腾会召唤一波敌人。消灭<b>所有</b>敌人即可净化图腾——随后下一座图腾解锁。");
        Zh("Activating a totem summons a wave. Defeat <b>every</b> enemy to purify it. The wave can't be skipped.",
           "激活图腾会召唤一波敌人。消灭<b>所有</b>敌人即可净化图腾。这波敌人无法跳过。");
        Zh("Active Missions", "进行中的任务");
        Zh("Additional models, textures and effects from the Unity Asset Store", "其他模型、贴图与特效来自 Unity 资源商店");
        Zh("Aethelgard Plate", "艾瑟加德板甲");
        Zh("Aethelgard's Vengeance", "艾瑟加德的复仇");
        Zh("Oathbreaker", "背誓者");
        Zh("Black glass cut in the Throne Room for the knight who became the Pale King. The light inside it never went out, and it hums in the hand as if it remembers whose it was.",
           "为那位后来成为苍白之王的骑士，在王座厅里切割而成的黑色玻璃。其中的光从未熄灭，握在手中时会嗡嗡作响，仿佛仍记得自己曾属于谁。");
        Zh("Aether Motherlode", "以太主矿脉");
        Zh("Aether shards leap toward you from farther afield.", "以太碎片会从更远的地方飞向你。");
        Zh("Aether shards spill heavier where you walk.", "你所经之处，以太碎片掉落更多。");
        Zh("Aim Assist", "辅助瞄准");
        Zh("Altar Hunter", "祭坛猎人");
        Zh("Always check the Notice Board in your Camp. It frequently offers new, lucrative contracts and missions.",
           "记得常去营地的告示板看看，上面经常会发布新的高报酬委托和任务。");
        Zh("Ambient", "环境音");
        Zh("Ambient Occlusion", "环境光遮蔽");
        Zh("Ambush", "伏击");
        Zh("Ambush!", "伏击！");
        Zh("An abandoned camp where woodcutters once thrived. Now, only restless bones remain among the logs.",
           "伐木工曾在此安居乐业的废弃营地。如今，木堆间只剩下不得安息的白骨。");
        Zh("An enemy is winding up. Watch the <b>red pulse</b> grow brighter — peak brightness means the strike lands NOW. Dash to evade.",
           "敌人正在蓄力。留意<b>红色脉冲</b>逐渐变亮——亮到顶点的那一刻，攻击就会落下。冲刺闪避！");
        Zh("An iron-marked captain leads the next patrol. End him and his honor guard.",
           "一名身负铁印的队长率领着下一支巡逻队。除掉他和他的亲卫队。");
        Zh("An overgrown statue of a nameless god. The enemies here are slightly more aggressive.",
           "一尊被草木吞没的无名神像。这里的敌人略显凶悍。");
        Zh("And then you emerged from the darkness. Another one who had nowhere else to go.",
           "然后，你从黑暗中走了出来。又一个无处可去的人。");
        Zh("Anointed champions of Aethelgard, sworn to steel and fire. A single Knight in the line can hold a breach the Levy would break against.",
           "受过涂油礼的艾瑟加德勇士，以钢铁与烈火立誓。阵线中只需一名骑士，便能守住足以让征召兵溃不成军的缺口。");
        Zh("Anointed champions of Aethelgard, sworn to steel and fire. A single Knight in the line can hold a breach the Militia would break against.",
           "受过涂油礼的艾瑟加德勇士，以钢铁与烈火立誓。阵线中只需一名骑士，便能守住足以让民兵溃不成军的缺口。");
        Zh("Anti-Aliasing", "抗锯齿");
        Zh("Are you sure?", "确定吗？");
        Zh("Armor", "护甲");
        Zh("Armored elites — few in number, huge in impact.", "重甲精锐——人数虽少，却能左右战局。");
        Zh("Articulated plate leggings, oiled against the rain of the borderlands.", "分节板甲护腿，上过油以抵御边境的雨水。");
        Zh("Assault", "强攻");
        Zh("Auto-Save", "自动保存");
        Zh("Available", "可进攻");
        Zh("Available Region", "可进攻区域");
        Zh("Axe", "斧");
        Zh("BACK", "返回");
        Zh("BACK TO CATEGORIES", "返回分类");
        Zh("BACK TO MENU", "返回菜单");
        Zh("BACKPACK", "背包");
        Zh("BACKPACK_BANKED", "背包物品已存入营地储备");
        Zh("BACKPACK_LOST", "背包遗失");
        Zh("BACKSTAB", "背刺！");
        Zh("BARRACKS", "兵营");
        Zh("BARROW_NO_ARMOUR_BODY", "里面已经没有盔甲了。你只好拿走钱财：{0} 颗钻石。");
        Zh("BARROW_NO_ARMOUR_TITLE", "古冢已遭洗劫");
        Zh("BASIC LEVY — OFFICER FEUDAL ONLY", "基础征召——仅限封建军官");
        Zh("BEHAVIOUR", "行为");
        Zh("BINDINGS", "按键绑定");
        Zh("BLACKSMITH'S FORGE", "铁匠铺");
        Zh("BLACKSMITH'S SHOP", "铁匠商店");
        Zh("BOARD_ACTIVE", "进行中的委托：{0} / {1}");
        Zh("BOARD_TITLE", "告示板");
        Zh("BUILD", "建造");
        Zh("Back", "返回");
        Zh("Back to Camp", "返回营地");
        Zh("Back to Menu", "返回菜单");
        Zh("Back to camp", "返回营地");
        Zh("Back to categories", "返回分类");
        Zh("Background music and ambient score.", "背景音乐与环境配乐。");
        Zh("Backpack", "背包");
        Zh("Bandit's Crossing", "强盗渡口");
        Zh("Barbarian", "野蛮人");
        Zh("Barbarian Axe", "野蛮人之斧");
        Zh("Barbarian's", "野蛮人的");
        Zh("Barbarian's Officer Axe", "野蛮人军官之斧");
        Zh("Barracks", "兵营");
        Zh("Basic Levy — Militia only", "基础征召——仅限民兵");
        Zh("Belt", "腰带");
        Zh("Belt of a Royal Order knight. The buckle is shaped as a falcon mid-strike.",
           "皇家骑士团骑士的腰带。带扣形如俯冲扑击的猎鹰。");
        Zh("Belt of the Royal Sash. Bears the bear-spirit clasp passed from sworn-brother to sworn-brother.",
           "皇家绶带团的腰带。饰有熊灵扣环，在结义兄弟之间代代相传。");
        Zh("Blood in the Air", "血腥弥漫");
        Zh("Bloodbound Pact", "血缚之约");
        Zh("Bloodstone Mines", "血石矿坑");
        Zh("Bloom", "泛光");
        Zh("Bone Tide", "骸骨狂潮");
        Zh("Bone Tide Eternal", "永恒骸骨狂潮");
        Zh("Boost contrast on HUD elements for visibility.", "增强 HUD 元素的对比度，使其更易辨认。");
        Zh("Boots", "靴子");
        Zh("Boots of the Hollow Sun. Each step is said to drive a foot deeper into hallowed soil.",
           "空洞之日的靴子。据说每走一步，都会在圣土中陷得更深一尺。");
        Zh("Borderless", "无边框");
        Zh("Boss", "首领");
        Zh("Brief freeze on heavy hits for impact. Disable for smoother combat.", "重击时短暂停顿，增强打击感。关闭后战斗更流畅。");
        Zh("Brightness", "亮度");
        Zh("Bring in enough aether shards to refill the war-stores.", "带回足够的以太碎片，填满战备库。");
        Zh("Build", "建造");
        Zh("Build the Storage Vault.", "建造储藏库。");
        Zh("Building", "建筑");
        Zh("Buildings produce resources while you're playing missions or away from the camp. Check the panel for current rate.",
           "无论你在执行任务还是离开营地，建筑都会持续产出资源。可在面板中查看当前产出速率。");
        Zh("Burn the hillside clean. Every skeleton, every wraith, every chained thing.",
           "把山坡烧个干净。每一具骷髅，每一个怨灵，每一个身缚锁链之物。");
        Zh("But one fire still burns. The last camp—and the old one who guarded it when all the others went out.",
           "但仍有一团火在燃烧。那是最后的营地——还有在其他火光尽数熄灭之时，依然守护着它的那位老人。");
        Zh("Buy", "购买");
        Zh("CAMERA", "镜头");
        Zh("CAMP HUB", "营地中心");
        Zh("CAMP STASH", "营地储备");
        Zh("CAMP_LEFTOVERS", "在斥候的遗物中找到：{0} 颗钻石");
        Zh("CANCEL", "取消");
        Zh("CB_BUILD_TIME", "建造时间：{0} 秒");
        Zh("CB_FEATURE_LABEL", "功能");
        Zh("CB_HAVE", "现有 {0}");
        Zh("CB_LEVEL_LABEL", "（{0} 级）");
        Zh("CB_MAX_LEVEL", "已达最高等级");
        Zh("CB_PRODUCTION_LABEL", "产量");
        Zh("CB_UNBUILT_LABEL", "（未建造）");
        Zh("CB_UPGRADE_TIME", "升级时间：{0} 秒");
        Zh("CHOOSE TACTIC", "选择战术");
        Zh("CLEAR THE AMBUSH!", "肃清伏兵！");
        Zh("CLEARED REGION", "已肃清区域");
        Zh("CLOSE", "关闭");
        Zh("CODEX", "典籍");
        Zh("COMPASS_E", "东");
        Zh("COMPASS_N", "北");
        Zh("COMPASS_S", "南");
        Zh("COMPASS_W", "西");
        Zh("CONQUER REWARDS", "征服奖励");
        Zh("CONTINUE", "继续");
        Zh("CONTROLS", "操作");
        Zh("CORRUPTED TOTEM", "腐化图腾");
        Zh("COST_DIAMONDS", "{0} 钻石");
        Zh("COST_FOOD", "{0} 食物");
        Zh("COST_STONE", "{0} 石料");
        Zh("COST_WOOD", "{0} 木材");
        Zh("CREDITS", "制作人员");
        Zh("CREDITS_END_TAGLINE", "艾瑟加德不会忘记。");
        Zh("CREDITS_HEADER_ART", "美术");
        Zh("CREDITS_HEADER_ASSETS", "素材与插件");
        Zh("CREDITS_HEADER_AUDIO", "音频");
        Zh("CREDITS_HEADER_COPYRIGHT", "版权");
        Zh("CREDITS_HEADER_DESIGN", "设计与程序");
        Zh("CREDITS_HEADER_ENGINE", "引擎");
        Zh("CREDITS_HEADER_FONTS", "字体");
        Zh("CREDITS_HEADER_LOCALISATION", "本地化");
        Zh("CREDITS_HEADER_STUDIO", "工作室");
        Zh("CREDITS_HEADER_THANKS", "特别鸣谢");
        Zh("CREDITS_THANKS_LINE", "献给每一位测试过、游玩过、始终相信着的人。");
        Zh("CRIT", "暴击");
        Zh("Camera sensitivity multiplier. 1 = default. Raise for snappy aim.", "镜头灵敏度倍率。1 = 默认。调高可让瞄准更跟手。");
        Zh("Camera shake on impacts and explosions. Disable if it causes discomfort.",
           "受击与爆炸时的画面震动。如引起不适，请关闭此项。");
        Zh("Camp Expansion", "营地扩建");
        Zh("Cancel", "取消");
        Zh("Captain Hunt", "统领猎杀");
        Zh("Cheap conscripts armed with pitchforks.", "手持草叉的廉价壮丁。");
        Zh("Chestplate", "胸甲");
        Zh("Choose", "选择");
        Zh("Choose Category", "选择类别");
        Zh("Cinematic focus blur during cutscenes and aim.", "过场动画与瞄准时的电影化焦点模糊。");
        Zh("Citadel Outskirts", "要塞外围");
        Zh("City Siege", "城池围攻");
        Zh("Clear", "清除");
        Zh("Cleared encounter — bonus loot dropped at the camp center. Wipe more groups to stack rewards.",
           "遭遇战已肃清——额外战利品已掉落在营地中央。消灭更多敌群可叠加奖励。");
        Zh("Close", "关闭");
        Zh("Codex Updated", "典籍已更新");
        Zh("Colorblind Mode", "色盲模式");
        Zh("Combat and world impact sounds.", "战斗及场景中的打击与碰撞音效。");
        Zh("Combat scaling. Easy / Normal / Hard / Hardcore. Hardcore disables checkpoints.",
           "战斗强度。简单 / 普通 / 困难 / 硬核。硬核模式将禁用检查点。");
        Zh("Complete the tutorial.", "完成教程。");
        Zh("Completed", "已完成");
        Zh("Confirm", "确认");
        Zh("Confront", "迎战");
        Zh("Conquer 12 regions.", "征服12个区域。");
        Zh("Conquer every region in Aethelgard.", "征服艾瑟加德的所有区域。");
        Zh("Conquer the Citadel Outskirts.", "征服要塞外围。");
        Zh("Conquer your first region.", "征服你的第一个区域。");
        Zh("Conquered", "已征服");
        Zh("Conquered territories provide passive income. Don't forget to regularly collect resources from your domain.",
           "已征服的领地会带来被动收益。别忘了定期从你的领土收取资源。");
        Zh("Construction Complete", "建造完成");
        Zh("Consumables", "消耗品");
        Zh("Continue", "继续");
        Zh("Controller Vibration", "手柄震动");
        Zh("Cord-and-plate belt of the Order. Three silver bells warn the wearer of curses.",
           "骑士团的绳缀甲片腰带。三枚银铃会在诅咒临近时为佩戴者示警。");
        Zh("Cost", "花费");
        Zh("Credits", "制作人员");
        Zh("Critical Hit", "暴击");
        Zh("Crude work of the Northclans. Hard wood, harder iron, and a leather thong stained with last winter's blood.",
           "北方氏族的粗陋手艺。木头硬，铁更硬，皮绳上还沾着去年冬天的血。");
        Zh("Crystal Lure", "水晶诱饵");
        Zh("Crystal Rush", "水晶狂涌");
        Zh("Crystal Vein", "水晶矿脉");
        Zh("Crystals:", "水晶：");
        Zh("Cursed Swampland", "诅咒沼泽");
        Zh("Custom", "自定义");
        Zh("Custom key bindings coming soon.", "自定义按键功能即将推出。");
        Zh("DAMAGE", "伤害");
        Zh("DEATH_RECAP_BOSSES", "斩杀首领");
        Zh("DEATH_RECAP_CAUSE", "死于{0}之手");
        Zh("DEATH_RECAP_CAUSE_UNKNOWN", "战死沙场");
        Zh("DEATH_RECAP_DIAMONDS", "获得钻石");
        Zh("DEATH_RECAP_ELITES", "斩杀精英");
        Zh("DEATH_RECAP_ENEMIES", "斩杀敌人");
        Zh("DEATH_RECAP_LEVELS_GAINED", "提升等级");
        Zh("DEATH_RECAP_LEVEL_REACHED", "达到等级");
        Zh("DEATH_RECAP_MISSIONS", "完成任务");
        Zh("DEATH_RECAP_PERFECT_DODGES", "完美闪避");
        Zh("DEATH_RECAP_SCROLLS", "寻回卷轴");
        Zh("DEATH_RECAP_TIME_SURVIVED", "存活时间");
        Zh("DEATH_RECAP_TITLE", "你的故事，到此为止");
        Zh("DEF", "防御");
        Zh("DEFEND THE TOTEM", "守护图腾");
        Zh("DEFENSE", "防御");
        Zh("DEPLOY ARMY", "派遣军队");
        Zh("DESCRIPTION", "描述");
        Zh("DESTROY THE ANCHORS FIRST", "先摧毁腐化锚点");
        Zh("DESTROY THE CORRUPTION ANCHORS", "摧毁腐化锚点");
        Zh("DIAMONDS", "钻石");
        Zh("DIFFICULTY", "难度");
        Zh("DIGGING", "挖掘中");
        Zh("DIG_INTERRUPTED", "挖掘被打断了！");
        Zh("DISCARD", "放弃更改");
        Zh("DISPLAY", "显示");
        Zh("DLG_FORGE_MOTHER_1", "[锻炉之母朝铁砧点了点头。铁锤在等着你。]");
        Zh("DLG_FORGE_MOTHER_2", "[她将三根手指按在唇上，再按到你的肩头。她的儿子们。如今是你。]");
        Zh("DLG_STRANGER_1", "陌生人：你身上有艾瑟加德城门的味道。我曾经熟悉那里。");
        Zh("DLG_STRANGER_2", "陌生人：以太碎片可不是水晶，朋友。它们曾是星辰。当我们再也献不出祈祷时，它们便坠落了。");
        Zh("DLG_STRANGER_3", "陌生人：我只是个修车的。别那样看着我。这车是真坏了。");
        Zh("DLG_STRANGER_4", "陌生人：曾经有一面旗帜。金底黑纹。如今已经烧没了。要是你找到一片残布，就带回来。");
        Zh("DLG_STRANGER_5", "陌生人：你在外面杀的每一个人，从前都是我们的同胞。你这么做没有错。只是，你得做那个记住他们的人。");
        Zh("Damage", "伤害");
        Zh("Damage Popups", "伤害数字");
        Zh("Damp the next blow with old steel and older oaths.", "以旧钢与更古老的誓言，卸去下一击的力道。");
        Zh("Day", "白天");
        Zh("Deadman's Gorge", "亡者峡谷");
        Zh("Decline", "拒绝");
        Zh("Deep Pockets", "鼓鼓行囊");
        Zh("Deep pits where slaves once mined stone. The undead miners still blindly swing their pickaxes.",
           "奴隶们曾在此开采石料的深坑。不死矿工至今仍在茫然地挥舞着鹤嘴锄。");
        Zh("Defeat", "战败");
        Zh("Defeat the Overlord in the Throne Room.", "在王座厅击败霸主。");
        Zh("Defeated", "已击败");
        Zh("Defense", "防御");
        Zh("Delete", "删除");
        Zh("Demolish", "拆除");
        Zh("Depth of Field", "景深");
        Zh("Description", "描述");
        Zh("Dialogue and narration.", "对话与旁白。");
        Zh("Diamond", "钻石");
        Zh("Diamonds", "钻石");
        Zh("Diamonds are persistent currency. <b>Carry them out alive</b> — they're spent in the Shop on weapons, armor, and meta.",
           "钻石是可永久保留的货币。<b>活着把它们带回来</b>——可在商店中用于购买武器、护甲和局外强化。");
        Zh("Diamonds are persistent currency. Carry them out alive — they're spent in the Shop on weapons, armor, and meta-upgrades.",
           "钻石是可永久保留的货币。活着把它们带回来——可在商店中用于购买武器、护甲和局外强化。");
        Zh("Diamonds:", "钻石：");
        Zh("Diamonds: {0}", "钻石：{0}");
        Zh("Difficulty", "难度");
        Zh("Disable camera bob, screen sway, and aggressive transitions.", "关闭镜头晃动、画面摇摆和剧烈的转场效果。");
        Zh("Drag back enough aether shards to feed the camp's furnace through dawn.",
           "拖回足够的以太碎片，让营地的熔炉一直烧到天明。");
        Zh("Drag to pan, scroll to zoom. Click an available region to see its rewards and deploy when ready.",
           "拖动以平移，滚动滚轮以缩放。点击可进攻的区域查看奖励，准备就绪后即可派遣。");
        Zh("Drill-yard gauntlets. The grip is sturdy; the knuckles, untested.", "校场操练用的护手。握感结实，指节却从未经过实战。");
        Zh("Dynamic Shadows", "动态阴影");
        Zh("ELIAS_HELMET_GIVE", "埃利亚斯：{0}颗钻石。出发前让铁匠给你的头盔淬炼一番——花不了几个钱，而且会一直跟着你。");
        Zh("ELIAS_WARCHEST_GIVE", "埃利亚斯：拿着这{0}颗钻石。够雇{1}名好手了——派他们去灌木林，让他们挣回这份钱。");
        Zh("ELITE windup detected. Dash (<b>SHIFT</b>) right as their flash peaks to trigger Perfect Dodge — guaranteed crit + slow-mo.",
           "精英正在蓄力。在其闪光最亮的瞬间冲刺（<b>SHIFT</b>）即可触发完美闪避——必定暴击 + 慢动作。");
        Zh("EMBARK ON JOURNEY", "踏上征途");
        Zh("ENCOUNTER CLEARED", "遭遇战已肃清");
        Zh("FINAL_BOSS_NAME", "苍白之王");
        Zh("FINAL_BOSS_OBJECTIVE", "终结那道命令");
        Zh("ENDING_LINE_1", "苍白之王倒下了。灰烬之冠下，是我们麾下的一名骑士——在最后一息间，他记起了自己的名字。");
        Zh("ENDING_LINE_2", "再无人发号施令，亡者纷纷倒下。骸骨狂潮退去了。");
        Zh("ENDING_LINE_3", "守望之火仍在燃烧。如今不再是为了震慑亡者——而是为了指引生者归家。");
        Zh("ENDING_LINE_FINAL", "你光复了艾瑟加德。");
        Zh("Elias: So it is done. I watched the mist lift from the map table — province by province, all the way to the throne.",
           "埃利亚斯：就这样结束了。我看着迷雾从地图上散去——一个行省接一个行省，直到王座。");
        Zh("Elias: I drew these borders once, for a king who is gone. I think I will draw them again. For whoever comes after us.",
           "埃利亚斯：我曾为一位早已不在的国王绘下这些疆界。我想，我会再画一次。为那些后来的人。");
        Zh("Elias: There is still land out there that has not heard the news. Take your time with it. It is ours now.",
           "埃利亚斯：外面还有些土地没听到这个消息。不必着急。如今它们属于我们了。");
        Zh("Elias: Every province on my map is ours. I never thought I would live to ink that.",
           "埃利亚斯：我地图上的每一个行省都是我们的了。我从没想过能活着亲手写下这一笔。");
        Zh("Elias: The Gates of Ruin have fallen. Nothing stands between you and the Throne Room now.",
           "埃利亚斯：毁灭之门已经陷落。如今你与王座厅之间再无阻隔。");
        Zh("Elias: The Pale King was one of ours once. A knight of our own banner — I marked his post on my maps myself.",
           "埃利亚斯：苍白之王曾是我们的人。他是我们麾下的骑士——他的岗位还是我亲手标在地图上的。");
        Zh("Elias: If anything of that man is left under the crown, he will remember. Do not let it stay your hand. End the order.",
           "埃利亚斯：如果那顶王冠下还残存着那个人的一丝影子，他会记起来的。别因此停下你的手。终结那道命令。");
        Zh("NG_BUTTON", "永恒轮回");
        Zh("NG_BUTTON_SUB", "新游戏+ · 第{0}轮 · 敌人 +{1}%");
        Zh("NG_CONFIRM_BODY", "艾瑟加德再度陷入黑暗——而这一次，亡者更加强大：\n<b>敌人生命与伤害 +{0}%</b>（第{1}轮）。");
        Zh("NG_KEEPS", "将随你保留");
        Zh("NG_KEEPS_LIST", "装备及其强化\n设置\n成就");
        Zh("NG_RESETS", "重新开始");
        Zh("NG_RESETS_LIST", "营地及其建筑\n全部 24 个区域\n佣兵与钻石");
        Zh("NG_CONFIRM_YES", "开始第{0}轮");
        Zh("ENGINEERING MASTERY", "工程精通");
        Zh("EQUIP", "装备");
        Zh("EQUIPPED", "已装备");
        Zh("EXIT", "退出");
        Zh("Each Forge level raises your in-mission <b>weapon damage</b>: +2% / +5% / +8% / +11% / +15%. Stacks on top of weapon stats.",
           "铁匠铺每提升一级，都会提高你在任务中的<b>武器伤害</b>：+2% / +5% / +8% / +11% / +15%。可与武器属性叠加。");
        Zh("Each armor piece can be levelled 0→5 in the Shop. Higher tier + level = bigger Power Score.",
           "每件护甲都可在商店中强化，等级 0→5。品阶 + 等级越高 = 战力越高。");
        Zh("Each armor piece can be levelled 0→5. Linear cost — no surprise spikes. Maxed sets unlock the toughest regions.",
           "每件护甲都可强化，等级 0→5。费用线性增长——不会突然暴涨。满级套装可解锁最艰险的区域。");
        Zh("Each kill stitches another scar shut.", "每一次击杀，都会缝合又一道伤疤。");
        Zh("Each level lets you pick one of three upgrades. Hover a card to read its effect, click to commit.",
           "每次升级可从三项强化中选择其一。将鼠标悬停在卡牌上可查看效果，点击即可确认。");
        Zh("Easy", "简单");
        Zh("Elias's quarters and cartography workshop. Upgrading it provides him with better tools to chart dangerous territories.",
           "埃利亚斯的居所兼制图工坊。升级后，他将获得更好的工具来绘制危险地域的地图。");
        Zh("Elias: A cart on its side and nobody about. Old bait, that. The dead learned it from the bandits. Glad you were quicker.",
           "埃利亚斯：一辆翻倒的马车，四下无人。老把戏了。亡者是跟强盗学的。幸好你手脚更快。");
        Zh("Elias: A fate-stone took your diamonds and laughed at you? It laughed at kings too. Do not take it personally.",
           "埃利亚斯：命运之石吞了你的钻石，还嘲笑你？它连国王都嘲笑过。别往心里去。");
        Zh("Elias: A pack led by one of the old guard, and you put him down. Aethelgard used to sing songs about less.",
           "埃利亚斯：一伙由昔日王家卫士率领的亡者，你把领头的放倒了。从前的艾瑟加德，比这小得多的功绩都有人为之传唱。");
        Zh("Elias: A patrol passed a wounded man on your road. Too late to help him, they said. Hard times make hard choices. I only hope we never get used to them.",
           "埃利亚斯：一支巡逻队在你走过的那条路上碰见了一个伤者。他们说，已经来不及救了。艰难的世道逼人做艰难的抉择。我只希望我们永远不要习以为常。");
        Zh("Elias: A scout limped in at dawn, swearing a stranger shared food with him on the road. I think I know which stranger.",
           "埃利亚斯：拂晓时一个斥候一瘸一拐地回来，发誓说路上有个陌生人分了吃的给他。我想我知道那个陌生人是谁。");
        Zh("Elias: A wrecked cart and nobody waiting by it? You were lucky. Don't count on that twice.",
           "埃利亚斯：一辆破马车，旁边竟没人埋伏？算你运气好。别指望还有下次。");
        Zh("Elias: Aethelgard will rise again. I feel it.", "埃利亚斯：艾瑟加德终将再度崛起。我感觉得到。");
        Zh("Elias: And you found one of the old letters. Keep it safe. There are not many left.",
           "埃利亚斯：你还找到了一封旧信。好好收着。这样的信已经不多了。");
        Zh("Elias: Another page of Aethelgard, carried home. You are rebuilding more than walls, you know.",
           "埃利亚斯：又一页艾瑟加德被带回了家。你要知道，你重建的不只是城墙。");
        Zh("Elias: Another time, then.", "埃利亚斯：那就下次吧。");
        Zh("Elias: Before you go. You are planning to walk into that province bare-headed, and I would rather not bury you.",
           "埃利亚斯：走之前等一下。你打算光着脑袋闯进那个行省，我可不想亲手埋了你。");
        Zh("Elias: Bought from a wandering trader, did you? Check the whetstone isn't painted wood.",
           "埃利亚斯：从流浪商人那儿买的？先看看那块磨刀石是不是刷了漆的木头。");
        Zh("Elias: Build me a drafting table here later, and I will chart a safe path to the forests.",
           "埃利亚斯：回头在这儿给我造一张绘图桌，我就能绘出一条通往森林的安全路线。");
        Zh("Elias: But the deeper you go into the Wastes, the older the magic gets. Do not underestimate them.",
           "埃利亚斯：但你越深入荒原，那里的魔法就越古老。千万别小看它们。");
        Zh("Elias: Centuries ago, the Ashen Blight ruined this kingdom. We must reclaim the 24 lost provinces.",
           "埃利亚斯：数百年前，灰烬腐疫毁了这个王国。我们必须夺回失落的24个行省。");
        Zh("Elias: Did you notice the black ash falling in the woods? That is the physical form of the Blight.",
           "埃利亚斯：你注意到林子里飘落的黑灰了吗？那就是腐疫的实体。");
        Zh("Elias: Good. Coin is easier to replace than you are.", "埃利亚斯：很好。钱没了还能再挣，你没了可补不回来。");
        Zh("Elias: I drew the very borders you now bleed to reclaim. It breaks my heart to see them ruined.",
           "埃利亚斯：你如今浴血夺回的疆界，正是我当年亲手绘下的。看它们沦为废墟，我心如刀割。");
        Zh("Elias: I have buried people who could handle themselves. Humour an old man.",
           "埃利亚斯：自认能照顾好自己的人，我也埋过不少。就当顺着我这个老头子吧。");
        Zh("Elias: I smell ash on the wind today...", "埃利亚斯：今天的风里有股灰烬味……");
        Zh("Elias: I wasn't always a ragged scout. I was the Chief Cartographer of Aethelgard.",
           "埃利亚斯：我并非一直是个衣衫褴褛的斥候。我曾是艾瑟加德的首席制图师。");
        Zh("Elias: If you find any ancient scrolls out there, bring them to me.",
           "埃利亚斯：要是你在外面找到什么古老的卷轴，就带来给我。");
        Zh("Elias: Interact with the table to plan your assaults. We need those territories back.",
           "埃利亚斯：与地图桌互动来筹划你的进攻。我们必须把那些领土夺回来。");
        Zh("Elias: It corrupts the land and the minds of those who fall in battle. Stay vigilant.",
           "埃利亚斯：它会腐化大地，也会腐化战死者的心智。务必保持警惕。");
        Zh("Elias: Keep your blade sharp. The outlands are unforgiving.", "埃利亚斯：刀刃要时刻磨利。外面的荒野可不讲情面。");
        Zh("Elias: Listen closely. This camp won't survive on scraps forever.",
           "埃利亚斯：听好了。这座营地不可能永远靠残羹剩饭撑下去。");
        Zh("Elias: Madness is sitting here and waiting for the Blight to reach us.",
           "埃利亚斯：坐在这里等着腐疫找上门，那才叫疯了。");
        Zh("Elias: Mud to the elbows. You found what the map promised, then? Maps rarely keep their promises.",
           "埃利亚斯：泥都糊到胳膊肘了。这么说，你找到地图上许诺的东西了？地图可很少信守承诺。");
        Zh("Elias: One province at a time. And it starts with this camp.", "埃利亚斯：一次收复一个行省。而一切，就从这座营地开始。");
        Zh("Elias: One province back. That changes what we can attempt next.",
           "埃利亚斯：夺回了一个行省。接下来我们能尝试的可就不一样了。");
        Zh("Elias: Roads that go nowhere were made to go somewhere, once. I'm glad someone still walks them.",
           "埃利亚斯：如今哪儿也通不到的路，当初也是为了通往某处而修的。我很欣慰还有人在走。");
        Zh("Elias: So don't. Raise the barracks, put coin in willing hands, and send them in your stead.",
           "埃利亚斯：那就别去。建起兵营，把钱交到愿意卖命的人手里，让他们替你去。");
        Zh("Elias: Something hunted you all night and you are still standing. Sometimes outlasting it is the whole of the victory.",
           "埃利亚斯：有东西追猎了你一整夜，而你还站着。有时候，熬过去就是全部的胜利。");
        Zh("Elias: Thank me by coming back.", "埃利亚斯：想谢我，就活着回来。");
        Zh("Elias: The Autumn Vales are now open to you. The woods there have burned to rust, and the dust hides more than leaves.",
           "埃利亚斯：秋之谷地如今已向你敞开。那里的树林已烧成锈色，尘土之下藏着的可不只是落叶。");
        Zh("Elias: The Blight never sleeps. Neither should we.", "埃利亚斯：腐疫从不沉睡。我们也不该。");
        Zh("Elias: The King's personal guard fell in those mountains. They are ruthless. Prepare yourself.",
           "埃利亚斯：国王的亲卫就殒命在那片山中。他们冷酷无情。做好准备。");
        Zh("Elias: The Northern Peaks are unlocked. The entire map of Aethelgard is restored.",
           "埃利亚斯：北方群峰已经解锁。艾瑟加德的全图终于复原了。");
        Zh("Elias: The Whispering Thicket is next on my charts, and it is no place to walk into alone.",
           "埃利亚斯：我地图上的下一处是低语灌木林，那可不是能独自闯进去的地方。");
        Zh("Elias: The alchemical lab is complete. The reagents cleared the faded ink on the parchments.",
           "埃利亚斯：炼金实验室建好了。试剂让羊皮纸上褪色的墨迹重新显现了。");
        Zh("Elias: The astrolabe is calibrated. I can finally chart a path through the magical blizzards.",
           "埃利亚斯：星盘校准好了。我终于能绘出一条穿越魔法暴风雪的路线了。");
        Zh("Elias: The fate-stone was kind to you. Be careful. It remembers its debts.",
           "埃利亚斯：命运之石待你不薄。小心些。它记得每一笔账。");
        Zh("Elias: The new table is perfect. I've charted the first 8 regions on the map behind me.",
           "埃利亚斯：新桌子好极了。我已经在身后的地图上标出了前8个区域。");
        Zh("Elias: The skeletons you fought? They are the cursed remains of Aethelgard's royal guard.",
           "埃利亚斯：你对付的那些骷髅？它们是艾瑟加德王家卫队受诅咒的遗骸。");
        Zh("Elias: The smith at the market will temper what you already carry. It costs less than you think and it holds between runs.",
           "埃利亚斯：集市上的铁匠能帮你淬炼身上现有的装备。花费比你想的少，而且效果不会随出征结束而消失。");
        Zh("Elias: The standing stones by the old road. That fire was yours? I saw the sky go clean over there.",
           "埃利亚斯：老路边那些立石。那把火是你放的？我看见那边的天空变干净了。");
        Zh("Elias: Then at least let them walk in ahead of you.", "埃利亚斯：那至少让他们走在你前头。");
        Zh("Elias: Those goods came out of an ambush, not a market. Next time, look at the ground around a wreck before you touch it.",
           "埃利亚斯：那些货是从伏击里来的，可不是集市。下回碰残骸之前，先看看周围的地面。");
        Zh("Elias: We are pushing them back. The Blight recedes where you walk.",
           "埃利亚斯：我们正在把它们逼退。你所到之处，腐疫便随之消退。");
        Zh("Elias: Word travels faster than the dead. They say you fed a wounded man on the road. Good. We are not the Blight.",
           "埃利亚斯：消息比亡者跑得快。听说你在路上给一个伤者吃了东西。很好。我们不是腐疫。");
        Zh("Elias: You are so close. Only the harshest lands remain.", "埃利亚斯：你已近在咫尺。只剩下最严酷的土地了。");
        Zh("Elias: You broke a curse out there. I can smell the ash of it on you. Sit by the fire tonight; it will pass.",
           "埃利亚斯：你在外面破除了一道诅咒。我能闻到你身上残留的灰烬味。今晚就坐在火边吧，会过去的。");
        Zh("Elias: You came back from a fate-stone smiling. That happens less often than the stories say. Don't tell the others.",
           "埃利亚斯：你从命运之石那儿笑着回来了。这种事可比传说里讲的少见。别告诉其他人。");
        Zh("Elias: You came back with full sacks. Some on that road came back with nothing at all.",
           "埃利亚斯：你满载而归。走那条路的人，有的什么都没能带回来。");
        Zh("Elias: You dug up a cache from a dead man's map. Every scout buries something and hopes no one else reads his maps. You did him a kindness.",
           "埃利亚斯：你照着死人的地图挖出了一处藏匿点。每个斥候都会埋点东西，又盼着别人读不懂他的地图。你也算是替他了了一桩心事。");
        Zh("Elias: You fight like a demon. It reminds me of the old days...", "埃利亚斯：你打起仗来像个恶魔。让我想起了从前……");
        Zh("Elias: You followed a road to where it ends. Most turn back. That is where the forgotten things are.",
           "埃利亚斯：你沿着一条路走到了尽头。大多数人都会折返。被遗忘的东西，恰恰就在那里。");
        Zh("Elias: You found one of the old letters out there. Bring it to my table some evening. I'd like to read it by candlelight.",
           "埃利亚斯：你在外面找到了一封旧信。哪天晚上把它带到我桌前来吧。我想就着烛光读一读。");
        Zh("Elias: You gambled at a fate-stone. I know that look. Everyone wears it after.",
           "埃利亚斯：你在命运之石那儿赌了一把。我认得这副神情。每个人事后都是这样。");
        Zh("Elias: You have the look of someone who did not sleep. The dead walked your trail, didn't they? Eat. Then rest.",
           "埃利亚斯：你看上去一宿没睡。亡者一路跟着你，是吧？先吃点东西，然后去歇着。");
        Zh("Elias: You killed the thing that hunted you in the dark. I heard the howling stop. So did the whole camp.",
           "埃利亚斯：你杀了那个在黑暗中追猎你的东西。我听见嚎叫声停了。整个营地都听见了。");
        Zh("Elias: You survived your first conquest. I knew you had the spark.",
           "埃利亚斯：你在第一次征服中活了下来。我就知道你身上有那团火。");
        Zh("Elias: You traded with a merchant out there? Mad, to sell where the dead walk. Or braver than all of us.",
           "埃利亚斯：你在外面跟商人做了买卖？在亡者横行的地方做生意，真是疯了。要么，就是比我们所有人都勇敢。");
        Zh("Elite Hunt", "精英猎杀");
        Zh("Elite tells are slower and hit harder. Perfect-dodge them with SHIFT to trigger a crit + slow-mo.",
           "精英的攻击前摇更慢，打得也更狠。用 SHIFT 完美闪避即可触发暴击 + 慢动作。");
        Zh("Elite tells are slower. Dash (<b>SHIFT</b>) right as the windup peaks to slow time and guarantee a critical follow-up.",
           "精英的攻击前摇更慢。在蓄力达到顶点的瞬间冲刺（<b>SHIFT</b>），即可减缓时间，并让下一击必定暴击。");
        Zh("Empty", "空");
        Zh("Empty Category", "该类别为空");
        Zh("Enemies", "敌人");
        Zh("Enemies are attacking! Use Left Mouse Button to fight back and watch your health.",
           "敌人来袭！用鼠标左键反击，并留意你的生命值。");
        Zh("Enemies drop XP shards. Fill the XP bar to level up and pick a new upgrade.",
           "敌人会掉落经验碎片。填满经验条即可升级，并选择一项新的强化。");
        Zh("Enemies drop XP shards. Fill the XP bar to level up and pick an in-run upgrade.",
           "敌人会掉落经验碎片。填满经验条即可升级，并选择一项局内强化。");
        Zh("Enemy", "敌人");
        Zh("Energy", "能量");
        Zh("Engineering Mastery", "工程精通");
        Zh("English · Ukrainian", "英语 · 乌克兰语");
        Zh("Enter", "进入");
        Zh("Equip", "装备");
        Zh("Equipped", "已装备");
        Zh("Escape!", "快逃！");
        Zh("Even the thickest helmet won't save you if you stand still. Keep moving during combat.",
           "站着不动的话，再厚的头盔也救不了你。战斗中要保持移动。");
        Zh("Every wound you deliver feeds you back a sip.", "你造成的每一道伤口，都会为你回馈一丝生命。");
        Zh("Executioner", "处刑人");
        Zh("Executioner's Edge", "处刑人之刃");
        Zh("Expands the magnetic radius for collecting experience crystals.", "扩大经验水晶的磁吸拾取范围。");
        Zh("Explore the World Map thoroughly. New territories can hide both vast riches and lethal dangers.",
           "仔细探索世界地图。新的领地中既可能藏有巨额财富，也可能潜伏着致命危险。");
        Zh("FEEDBACK", "反馈");
        Zh("FIND AND PURIFY THE TOTEM", "找到并净化图腾");
        Zh("FIND_HUNTER", "已留在营地：食物 {0}，木材 {1}");
        Zh("FIND_PROSPECTOR", "矿渣堆里：钻石 {0}，石料 {1}");
        Zh("FIND_SHRINE", "道路记得你。伤口愈合，你在本区域的攻击也更加沉重（+5%）。");
        Zh("FIND_TRAVELLER", "他的行囊中：钻石 {0}，食物 {1}");
        Zh("FMOD Studio by Firelight Technologies", "FMOD Studio，Firelight Technologies 出品");
        Zh("FOOD", "食物");
        Zh("FPS Cap", "帧率上限");
        Zh("FREE THE CAPTIVE — DEFEAT THE GUARDS!", "解救俘虏——击败守卫！");
        Zh("FULL", "已满");
        Zh("FXAA", "FXAA");
        Zh("Failed", "失败");
        Zh("Farmers with pitchforks and stubborn courage. Cheap to hire, quick to fall, but a full line of them turns a hopeless assault into an even one.",
           "手握草叉、凭一股倔劲上阵的农夫。雇佣便宜，倒下也快，但只要排满一整列，就能把一场毫无胜算的强攻扭转成势均力敌。");
        Zh("Field Medicine", "战地医术");
        Zh("Field of View", "视野");
        Zh("Fill your entire mercenary roster (5 units).", "招满全部佣兵编制（5 名）。");
        Zh("Final Stand", "背水一战");
        Zh("First Blood", "第一滴血");
        Zh("First Steps", "初出茅庐");
        Zh("Five captains in the field tonight. Bring back proof of all five.", "今夜野外有五名队长出没。五人的凭证，一个都不能少。");
        Zh("Flip vertical look direction. Down on the mouse looks up.", "翻转垂直视角方向。鼠标向下移动时视角朝上。");
        Zh("Food", "食物");
        Zh("For Hire", "招兵买马");
        Zh("Forest Patrol", "森林巡逻");
        Zh("Forged in the Royal Smithy. What a knight receives at his vigil — plain steel, perfect balance.",
           "出自皇家铁匠铺。骑士在受封前夜守夜时领受之剑——素钢无饰，平衡完美。");
        Zh("Forged sinew. Each layer means another swing you outlast.", "锻铁般的筋骨。每多一层，就能多扛住一击。");
        Zh("Forgotten Shrine", "遗忘神龛");
        Zh("Four minutes alone against everything in the wood. The wall comes after.",
           "独自在林中抵挡一切，撑过四分钟。城墙的事，之后再说。");
        Zh("Frontline Trench", "前线战壕");
        Zh("Fullscreen", "全屏");
        Zh("Fullscreen (exclusive), Borderless (snappy alt-tab), or Windowed.",
           "全屏（独占）、无边框（Alt-Tab 切换迅速）或窗口化。");
        Zh("GAMEPAD", "手柄");
        Zh("GAMEPLAY", "游戏");
        Zh("GENERAL", "通用");
        Zh("GENERATING WORLD... {0}%", "正在生成世界……{0}%");
        Zh("GRAPHICS", "画面");
        Zh("GRENADE", "手雷");
        Zh("GUARD ARC", "防御角度");
        Zh("GUIDE_BUILD_BARRACKS", "建造兵营");
        Zh("GUIDE_BUILD_LODGE", "升级斥候小屋");
        Zh("GUIDE_BUILD_STORAGE", "建造储藏库");
        Zh("GUIDE_CONQUER_FIRST", "征服你的第一个区域");
        Zh("GUIDE_FINAL_PUSH", "攻入王座厅——终结腐疫");
        Zh("GUIDE_HIRE_MERC", "雇佣你的第一名佣兵");
        Zh("GUIDE_HIRE_MERCS", "在兵营雇佣一名佣兵");
        Zh("GUIDE_HIRE_SQUAD", "在兵营雇佣 {0} 名佣兵");
        Zh("GUIDE_MIDGAME_REGION", "继续深入——征服沉没前哨");
        Zh("GUIDE_NOTICE_BOARD", "查看告示板上的任务");
        Zh("GUIDE_PLATE_TITLE", "营地任务");
        Zh("GUIDE_REACH_CITY", "进军要塞外围");
        Zh("GUIDE_SEND_ARMY", "派遣军队前往自动战斗区域");
        Zh("GUIDE_STEP_DONE", "目标完成！");
        Zh("GUIDE_TALK_ELIAS", "与埃利亚斯交谈");
        Zh("GUIDE_TALK_ELIAS_AGAIN", "回去找埃利亚斯——他有消息");
        Zh("GUIDE_TALK_ELIAS_HELMET", "出发前先与埃利亚斯谈谈");
        Zh("GUIDE_UPGRADE_HELMET", "在商店强化一顶头盔");
        Zh("GUIDE_USE_MAP_TABLE", "打开地图桌（按 E）");
        Zh("GUIDE_VISIT_SHOP", "前往商店强化装备");
        Zh("Game Design, Programming, Level Design", "游戏设计、程序、关卡设计");
        Zh("Game Language", "游戏语言");
        Zh("Game text language. Voice remains in its original language unless changed below.",
           "游戏文本的语言。除非在下方另行更改，语音将保持原始语言。");
        Zh("Gamma", "伽马");
        Zh("Gates of Ruin", "毁灭之门");
        Zh("Gather Wood", "采集木材");
        Zh("Gauntlets", "护手");
        Zh("Gauntlets blessed at the Hollow Sun chapel. Filigree of holy runes.",
           "在空洞之日礼拜堂受过祝福的护手，饰有神圣符文花丝。");
        Zh("Gauntlets fitted by the Royal Master Smith. The plates whisper when fingers close.",
           "皇家首席铁匠量身打造的护手。手指合拢时，甲片会发出低语。");
        Zh("Gems are incredibly rare. Spend them wisely and save them for the most crucial upgrades.",
           "宝石极为稀有。务必谨慎使用，把它们留给最关键的升级。");
        Zh("Generate Mission", "生成任务");
        Zh("Getting dizzy from the action? You can always disable Screen Shake or adjust your Mouse Sensitivity in the Settings menu.",
           "战斗看得头晕？你随时可以在设置菜单中关闭屏幕震动，或调整鼠标灵敏度。");
        Zh("Give Up", "放弃");
        Zh("Give up", "放弃");
        Zh("Gloves", "手套");
        Zh("God rays through fog. Expensive on lower-end GPUs.", "穿透雾气的体积光。在低端显卡上性能开销较大。");
        Zh("Gold", "金币");
        Zh("Greaves", "护腿");
        Zh("Grenades are your best friend against a crowd. Use them to thin the enemy ranks before drawing your sword.",
           "面对成群的敌人，手雷是你最好的朋友。拔剑之前，先用它削弱敌阵。");
        Zh("HAUL_BACKPACK_FULL_BODY", "箱子里有补给，可你已经没地方装了。");
        Zh("HAUL_BACKPACK_FULL_TITLE", "背包已满");
        Zh("HAUL_FAIR", "找到补给");
        Zh("HAUL_HOARD", "宝藏成山！");
        Zh("HAUL_MEAGRE", "所剩无几");
        Zh("HAUL_RICH", "丰厚的储藏");
        Zh("HEALTH", "生命");
        Zh("HINT_MERCHANT", "流浪商人可以用你携带的物资换取增益，效果持续到你离开本区域为止——与其把收获带回营地，不如就地用掉。");
        Zh("HINT_NIGHT_HUNT", "有些夜里，会有一支猎群来追杀你。它们会循着你的踪迹而来：击杀猎群头领可获得丰厚奖励，或者一直移动，撑到黎明。");
        Zh("HINT_TREASURE", "一张残破的地图上标着一处埋藏的宝藏。找到标记的地点，然后按住 E 挖掘——挖掘时一旦受击便会前功尽弃。");
        Zh("HIRE", "雇佣");
        Zh("HOLD THE TOTEM — PURIFYING", "守住图腾——净化中");
        Zh("HOLD [E] TO BUILD", "按住 [E] 建造");
        Zh("HOLD [E] TO UPGRADE", "按住 [E] 升级");
        Zh("HP", "生命值");
        Zh("HUD", "界面显示");
        Zh("HUNTER'S CABIN", "猎人小屋");
        Zh("HUNT_DAWN", "天亮了——猎群退去。");
        Zh("HUNT_LEADER", "猎群头领");
        Zh("HUNT_SUB", "一支猎群盯上了你的踪迹");
        Zh("HUNT_TITLE", "夜猎");
        Zh("HUNT_WON_SUB", "失去头领，猎群四散奔逃。");
        Zh("HUNT_WON_TITLE", "猎群头领已倒下");
        Zh("Halfway", "行程过半");
        Zh("Hard", "困难");
        Zh("Hard frame-rate cap. Unlimited = no cap. Lower caps reduce heat / battery.",
           "硬性帧率上限。无限制 = 不设上限。上限越低，发热和耗电越少。");
        Zh("Hardcore", "硬核");
        Zh("Health", "生命");
        Zh("Heavy armor provides excellent protection against direct hits, but it slows you down. Find your perfect balance in battle.",
           "重甲能有效抵御正面攻击，但会拖慢你的速度。在战斗中找到最适合你的平衡吧。");
        Zh("Heavy belt with hooks for spoils — purse, hatchet, a saint's finger.",
           "带挂钩的厚重腰带，用来挂战利品——钱袋、手斧，或是一截圣徒的手指。");
        Zh("Helm", "头盔");
        Zh("Helm dredged from beneath the Bloodstone Mines. It is not iron. The smiths refuse to name what it is.",
           "从血石矿坑深处打捞出的头盔。它不是铁打的。铁匠们都不肯说出它到底是什么。");
        Zh("Helm of the Crown's Companion. The visor is inlaid with silver bear-spirit runes.",
           "王之伴卫的头盔。面甲上镶嵌着银质熊灵符文。");
        Zh("Helm of the Hollow Sun. The seer's prayer is etched along the cheekguard.",
           "空洞之日的头盔。护颊上刻着先知的祷文。");
        Zh("Helmet", "头盔");
        Zh("Here, survival is not by the sword, but by hard work. Every felled tree, every stone is a wall between us and the Wasteland.",
           "在这里，活下去靠的不是刀剑，而是辛苦劳作。每一棵伐倒的树、每一块石头，都是挡在我们与荒原之间的一道墙。");
        Zh("Hidden caches of stolen goods remain here, guarded by the ghosts of greedy mercenaries.",
           "这里仍藏着成批的赃物，由贪婪佣兵的亡魂看守。");
        Zh("High", "高");
        Zh("High Contrast", "高对比度");
        Zh("High Contrast UI", "高对比度界面");
        Zh("Highland Purge", "高地肃清");
        Zh("Hire your first mercenary.", "雇佣你的第一名佣兵。");
        Zh("Hit-Stop FX", "打击停顿效果");
        Zh("Hoard 2000 diamonds at once.", "同时持有 2000 颗钻石。");
        Zh("Hoarder's Gaze", "囤积者之眼");
        Zh("Hobnail boots of the Aethelgard infantry. The soles still bite cobblestone.",
           "艾瑟加德步兵的平头钉靴。鞋底至今仍能牢牢咬住鹅卵石路面。");
        Zh("Hold <b>E</b> to begin an upgrade. Each tier raises production and unlocks a stronger passive bonus.",
           "按住 <b>E</b> 开始升级。每提升一级都会增加产量，并解锁更强的被动加成。");
        Zh("Hold <b>E</b> to begin an upgrade. Resources are spent up-front. The build finishes over time — even when you're on a run.",
           "按住 <b>E</b> 开始升级。资源会预先扣除。升级需要一段时间才能完成——即使你外出征战，也会继续进行。");
        Zh("Hold <b>E</b> to start construction. Resources are spent up-front. The build runs on a real-time timer — even while you're away.",
           "按住 <b>E</b> 开始建造。资源会预先扣除。建造按现实时间计时——即使你不在，也会继续进行。");
        Zh("Hold <b>G</b> to aim a grenade — releases when you let go. Slows time while aiming.",
           "按住 <b>G</b> 瞄准手雷——松开即投出。瞄准时时间会变慢。");
        Zh("Hold <b>LMB</b> to chain melee swings. Killing enemies grows the STACK — every 15 stacks adds a damage multiplier.",
           "按住 <b>LMB</b> 连续近战挥砍。击杀敌人会累积叠层——每满 15 层，伤害倍率提升一档。");
        Zh("Hold <b>LMB</b> to chain swings.", "按住 <b>LMB</b> 连续挥砍。");
        Zh("Hold <b>Q</b> to raise your shield. Press it just as the ring closes to PARRY — that staggers the attacker. The guard only covers the FRONT, and pink swings go straight through it.",
           "按住 <b>Q</b> 举盾。在光圈收拢的瞬间按下即可招架，使攻击者陷入踉跄。防御只能覆盖正面，而且粉色攻击会直接穿透防御。");
        Zh("Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw.",
           "按住 <b>RMB</b> 瞄准手雷。瞄准时时间会变慢。松开即可投掷。");
        Zh("Hold <b>RMB</b> to aim a grenade. Time slows while aiming. Release to throw. Cooldown — don't waste it on stragglers. You can also cancel aiming a grenade using LMB.",
           "按住 <b>RMB</b> 瞄准手雷。瞄准时时间会变慢。松开即可投掷。手雷有冷却时间——别浪费在零星的敌人身上。你也可以按 LMB 取消瞄准。");
        Zh("Hold [E] to Build", "按住 [E] 建造");
        Zh("Hold position while the runners get clear. Don't die. Don't move.", "守住阵地，掩护撤退的人脱身。别死。别动。");
        Zh("Hold the Line", "坚守防线");
        Zh("Hold to Sprint", "按住疾跑");
        Zh("Hold {0}", "按住 {0}");
        Zh("Hollow Siege / Aethelgard", "Hollow Siege / 艾瑟加德");
        Zh("Homestead", "安家落户");
        Zh("How far from the camera shadows are rendered, in metres.", "以镜头为起点的阴影渲染距离（单位：米）。");
        Zh("How large subtitle text is rendered.", "字幕文字的显示大小。");
        Zh("Howling Valley", "嚎叫山谷");
        Zh("I can handle myself.", "我一个人应付得来。");
        Zh("I work better alone.", "我独来独往惯了。");
        Zh("I'll raise a company.", "我去招一支小队。");
        Zh("INCOMING ATTACK", "敌军来袭");
        Zh("INVENTORY", "物品栏");
        Zh("In Progress", "进行中");
        Zh("Increases maximum health capacity. Allows you to withstand more hits.", "提高生命上限，让你能承受更多攻击。");
        Zh("Increases movement speed and tactical maneuverability on the battlefield.", "提高移动速度和战场上的战术机动性。");
        Zh("Increases the kinetic force of your weapon, allowing you to break through enemy lines faster.",
           "提高武器的冲击力，让你更快地突破敌阵。");
        Zh("Insufficient resources", "资源不足");
        Zh("Internal resolution as % of output. Lower for more FPS, higher for super-sampling.",
           "内部渲染分辨率（占输出分辨率的 %）。调低可提升 FPS，调高则进行超采样。");
        Zh("Invert Y Axis", "反转Y轴");
        Zh("Invest wood, stone, and food to upgrade your controlled regions. Higher levels yield more resources per hour.",
           "投入木材、石料和食物来升级你控制的区域。等级越高，每小时产出的资源越多。");
        Zh("Investigate the Outpost", "调查前哨");
        Zh("Iron", "铁");
        Zh("Iron Oathkeeper", "钢铁守誓者");
        Zh("Ironpeak Pass", "铁峰隘口");
        Zh("Issue chestplate of the city watch. The lining still smells of mothproof.",
           "城防卫队的制式胸甲。内衬仍残留着樟脑味。");
        Zh("Items", "物品");
        Zh("Keen Eye", "鹰眼");
        Zh("Keep the high pass watched. If you fall, the eastern villages fall with you.",
           "守好高处的隘口。你若倒下，东边的村庄也会随你一同沦陷。");
        Zh("Kingdom Restored", "王国光复");
        Zh("Kingdom of Aethelgard", "艾瑟加德王国");
        Zh("Knight", "骑士");
        Zh("Knight's boots, weighted for the saddle and slow on broken ground.",
           "骑士的靴子，为马上作战而加重，走在崎岖地面上却很迟缓。");
        Zh("Knight's helm forged in the Royal Smithy. The visor still carries the king's seal.",
           "皇家铁匠铺锻造的骑士头盔。面甲上仍带着国王的印记。");
        Zh("LANGUAGE", "语言");
        Zh("LETTER_FOLD_HINT", "[E] 折起信件");
        Zh("LETTER_KICKER_ROAD", "在路上拾得");
        Zh("LETTER_KICKER_SCOUT", "一名受伤的斥候交给你的");
        Zh("LETTER_KICKER_SCOUT_CAMP", "塞在一名阵亡斥候的行囊里");
        Zh("LETTER_KICKER_TRAVELLER", "留在一位旅人的坟前");
        Zh("LEVEL UP", "升级");
        Zh("LEVELUP_SUBTITLE", "等级 {0}  ·  选择一项强化");
        Zh("LOAD", "读取");
        Zh("LOAD GAME", "读取存档");
        Zh("LOADING ASSETS... {0}%", "正在加载资源……{0}%");
        Zh("LOADING_STAGE_ASSETS", "正在加载资源");
        Zh("LOADING_STAGE_WORLD", "正在生成世界");
        Zh("LOADING_TIP", "提示");
        Zh("LORE_AETHELGARD_FALL_BODY",
           "苍白之王初次挥师南下之时，我们的编年史在半句话处戛然而止。留下的只有白骨与灰烬——还有我们点燃的守望之火，用以铭记：这个王国，曾是孩子们能安然入睡、不会梦见利齿的地方。");
        Zh("LORE_AETHELGARD_FALL_TITLE", "艾瑟加德的陷落");
        Zh("LORE_AETHER_SHARDS_BODY", "它们不是水晶。它们是星辰冷却后的哀恸，坠落于漫长的围城之中。带得太多，你就会听见它们诞生那一刻所唱的歌——那是某种本不该降生之物的歌。");
        Zh("LORE_AETHER_SHARDS_TITLE", "以太碎片");
        Zh("LORE_BLOOD_OATH_BODY",
           "一千二百人立下此誓。一年之内，一千一百九十八人背弃了它。只有两人坚守。我们不知道是哪两个——只知道那年冬天落在城门上的雪，此后再没有在任何一个春天融化。");
        Zh("LORE_BLOOD_OATH_TITLE", "城门前的血誓");
        Zh("LORE_BONE_TIDE_BODY",
           "亡者不会自行复生。他们是被“唤起”的。某位领主仍盘踞在迷雾彼端的某座城堡里，像吆喝牛群进屠宰场一样，命令他们起身。找到那座城堡。找到那个领主。终结那道命令。");
        Zh("LORE_BONE_TIDE_TITLE", "论骸骨狂潮");
        Zh("LORE_DEAD_RIVER_BODY",
           "高地之下有一条河，没有鱼在其中游弋，也没有马肯饮它的水。有人说，那是苍白之王划下的边界。也有人说，王国那些未被应允的祈祷都流去了那里，它们沉入水底，等待有人倾听。");
        Zh("LORE_DEAD_RIVER_TITLE", "论死河");
        Zh("LORE_EMPTY_TITLE", "—");
        Zh("LORE_FORGE_MOTHER_BODY",
           "三个儿子。两个，她眼看着他们走出旧维尔的城门。第三个，她亲手送进了自己锻炉的火中，而他心甘情愿。因为王国需要一把永不折断的剑，而唯有母亲的悲恸，才是淬得住钢的淬火之水。");
        Zh("LORE_FORGE_MOTHER_TITLE", "锻母之约");
        Zh("LORE_NIGHT_BUFF_BODY",
           "阳光是一种微小的公正，每天清晨都会归来。亡者记得公正，并为之羞愧。他们等待着世界对谁都不公的时刻，然后夺取他们一直渴望的东西：再一次进食的机会。");
        Zh("LORE_NIGHT_BUFF_TITLE", "为何亡者在夜间更强");
        Zh("LORE_STRANGER_BODY", "他说他的马车坏了。他说木材能修好它。他说了很多话。但第二波来袭时他没有逃，目光也从未离开过你。无论是谁派他来的，那人都在记账。");
        Zh("LORE_STRANGER_TITLE", "马车旁的陌生人");
        Zh("LORE_THE_FORGE_BODY",
           "锻母从不说话。她在旧维尔崩裂之时失去了舌头，有人要给她一条新的，她也不肯要。她以三拍的节奏拉动风箱：吸。呼。静默。那静默，是留给她儿子们的名字的。");
        Zh("LORE_THE_FORGE_TITLE", "营地铁匠铺");
        Zh("LORE_THE_PALE_KING_BODY",
           "……据说他曾是我们旗下的一名骑士，倒在艾瑟加德的城门前，又被某种从护城河里爬出来的东西唤醒。若真如此，那顶王冠之下的某处，仍有一个听见自己名字就会瑟缩的人。");
        Zh("LORE_THE_PALE_KING_TITLE", "残篇：苍白之王");
        Zh("LORE_TOTEMS_BODY",
           "第一位守望者用已沦陷村庄的炉石雕出了它们。每座图腾都封存着一个名字。当你准确地击中它，那个名字便得以解脱，一个被束缚在苍白之王大军中的灵魂，终于步入长眠。");
        Zh("LORE_TOTEMS_TITLE", "论净化图腾");
        Zh("LORE_WATCHFIRE_BODY",
           "我们点燃它们，不为取暖，也不为照明。我们点燃它们，是为了让亡者知道界线在哪里。让亡者记住：到此为止，不得再进。让亡者在最长的那一夜看见火光，想起自己也曾惧怕过它。");
        Zh("LORE_WATCHFIRE_TITLE", "论守望之火");
        Zh("LUMBERJACK'S HUT", "伐木小屋");
        Zh("LVL", "等级");
        Zh("LVL: {0}", "等级：{0}");
        Zh("Land a Perfect Dodge.", "完成一次完美闪避。");
        Zh("Large", "大");
        Zh("Lay the first stones for a new outpost. The wood comes from your hand.",
           "为新的前哨奠下第一块基石。木材得靠你亲手去取。");
        Zh("Legguards", "腿甲");
        Zh("Level", "等级");
        Zh("Level {0}", "等级 {0}");
        Zh("Lighter step, longer stride. The blade always arrives first.", "步伐更轻，步幅更大。刀锋总是先到一步。");
        Zh("Limit FPS", "限制帧率");
        Zh("Load", "读取");
        Zh("Load Game", "读取存档");
        Zh("Locked", "未解锁");
        Zh("Long Watch", "长夜守望");
        Zh("Lore Master", "博学者");
        Zh("Low", "低");
        Zh("Low HP Vignette", "低生命值暗角");
        Zh("MAP", "地图");
        Zh("MAP_CONFIRM_UPGRADE", "<color=#FFD700>确认</color>");
        Zh("MAP_FOUND_SUB", "上面标着一处藏宝点。在你的地图上找到它。");
        Zh("MAP_FOUND_TITLE", "残破的地图");
        Zh("MAX", "满级");
        Zh("MAX LEVEL", "已满级");
        Zh("MAX LEVEL REACHED", "已达到最高等级");
        Zh("MELEE", "近战");
        Zh("MENU_CONFIRM_NEW_GAME", "开始新游戏？\n\n所有营地进度、已征服的区域和佣兵都将丢失。设置与商店解锁内容会保留。");
        Zh("MENU_CONFIRM_QUIT", "退出游戏？");
        Zh("MENU_CONFIRM_QUIT_HINT", "再次点击退出 · 按 Esc 取消");
        Zh("MENU_NEW_GAME_YES", "重新开始");
        Zh("MENU_SUBTITLE", "艾瑟加德王国");
        Zh("MERCHANT_AGAIN", "商人：还需要别的吗？");
        Zh("MERCHANT_BOUGHT", "已购买：{0}");
        Zh("MERCHANT_FAREWELL", "再会。");
        Zh("MERCHANT_GREET", "商人：路途漫漫，亡者又从不睡觉。上路之前，要不要买点什么？");
        Zh("MERCHANT_LEAVE", "不用了，谢谢。");
        Zh("MERCHANT_MAP_REFUND", "商人收回了地图——这里已经没有可挖的地方了。");
        Zh("MERCHANT_POOR", "商人：这点钱可不够，朋友。");
        Zh("MERCHANT_SOLD", "商人：好眼光。还要什么？");
        Zh("MERCHANT_SOLD_OUT", "商人：我就带了这些。一路平安。");
        Zh("MERC_ARMY_DEPLOYMENT", "军队派遣");
        Zh("MERC_ARMY_SCORE", "军队战力：{0}");
        Zh("MERC_AVAILABLE", "可用：{0}");
        Zh("MERC_BARRACKS_TITLE", "兵营");
        Zh("MERC_BTN_DEPLOY", "派遣军队");
        Zh("MERC_BTN_HIRE", "雇佣");
        Zh("MERC_BTN_MARCH", "出征");
        Zh("MERC_BTN_MAX", "满级");
        Zh("MERC_BTN_UPGRADE", "升级");
        Zh("MERC_DEFEAT", "战败");
        Zh("MERC_DEFEAT_TEXT", "你的军队被击溃了。该区域仍被敌人占据。");
        Zh("MERC_ENEMY_POWER", "敌方战力：{0}");
        Zh("MERC_ENEMY_STRENGTH", "敌方兵力：{0}");
        Zh("MERC_EXPECTED_LOSSES", "预计伤亡：{0}-{1}");
        Zh("MERC_EXPECTED_LOSSES_NONE", "预计伤亡：—");
        Zh("MERC_IN_SQUAD", "已编入小队");
        Zh("MERC_LEVEL_HEADER", "等级 {0}");
        Zh("MERC_LEVEL_XY", "等级 {0} / {1}");
        Zh("MERC_LOSSES_LINE", "伤亡：{0} / {1}");
        Zh("MERC_MAX_LEVEL", "已满级");
        Zh("MERC_NEXT_LEVEL", "下一级");
        Zh("MERC_OWNED", "拥有：{0}");
        Zh("MERC_PERKS_MAXED", "兵营的全部加成均已解锁。");
        Zh("MERC_PHASE_FIGHTING", "交战中");
        Zh("MERC_PHASE_MARCHING", "行军中");
        Zh("MERC_PHASE_RETURNING", "返程中");
        Zh("MERC_RISK_EVEN", "势均力敌");
        Zh("MERC_RISK_FAVOURABLE", "占优");
        Zh("MERC_RISK_LABEL", "风险：{0}");
        Zh("MERC_RISK_OVERWHELMING", "压倒性优势");
        Zh("MERC_RISK_RISKY", "凶险");
        Zh("MERC_RISK_SUICIDAL", "有去无回");
        Zh("MERC_SQUAD", "小队");
        Zh("MERC_TAB_HIRE", "雇佣");
        Zh("MERC_TAB_UPGRADE_BARRACKS", "升级兵营");
        Zh("MERC_TAB_UPGRADE_UNITS", "升级兵种");
        Zh("MERC_TACTIC_DESC_AMBUSH", "伏击——行军时间 ×0.6，胜率 +8%。一旦失败则损失惨重（伤亡 ×1.6）。");
        Zh("MERC_TACTIC_DESC_ASSAULT", "强攻——常规行军。无论胜负，伤亡均略有减少（胜 ×0.9 / 败 ×0.8）。");
        Zh("MERC_TACTIC_DESC_SIEGE", "围攻——行军时间 ×2，胜率 +12%。攻城器械可使伤亡减半（×0.5 / ×0.6）。");
        Zh("MERC_TOAST_ARMY_FULL", "小队已满（上限 {0} 人）");
        Zh("MERC_TOAST_DEFEAT", "在{0}战败。{1} 人阵亡。");
        Zh("MERC_TOAST_DEPLOYED", "{0} 名士兵正向{1}进军");
        Zh("MERC_TOAST_VICTORY", "{0}告捷！+◆{1}");
        Zh("MERC_TRAVEL_TIME", "行军时间：{0}");
        Zh("MERC_UNIT_KNIGHT", "骑士");
        Zh("MERC_UNIT_MILITIA", "民兵");
        Zh("MERC_UNIT_RANGER", "游侠");
        Zh("MERC_VICTORY", "胜利");
        Zh("MERC_VICTORY_TEXT", "你的军队击溃了守军。");
        Zh("MERC_WIN_PROBABILITY", "胜率");
        Zh("MILESTONE_LEVEL_HP", "Lv.{0} 里程碑：最大生命值 +10");
        Zh("MISSION_DONE_TAG", "已完成");
        Zh("MISSION_OBJECTIVE_LABEL", "目标");
        Zh("MISSION_RES_FOOD", "{0} 食物");
        Zh("MISSION_RES_GEMS", "{0} 钻石");
        Zh("MISSION_RES_STONE", "{0} 石料");
        Zh("MISSION_RES_WOOD", "{0} 木材");
        Zh("MISSION_REWARDS_LABEL", "奖励：");
        Zh("MISSION_REWARD_CAPTION", "奖励");
        Zh("MISSION_TARGET_LABEL", "目标：{0}");
        Zh("MIX", "混音");
        Zh("MOUSE & CAMERA", "鼠标与镜头");
        Zh("MOUSE & KEYBOARD", "键盘与鼠标");
        Zh("MOVEMENT", "移动");
        Zh("Main Menu", "主菜单");
        Zh("Main Quest", "主线任务");
        Zh("March of War", "挥师出征");
        Zh("Master", "主音量");
        Zh("Master Architect", "建筑大师");
        Zh("Master post-processing toggle (bloom + grading + DOF).", "后期处理总开关（泛光 + 调色 + 景深）。");
        Zh("Master quality preset. Overrides individual tiers below.", "整体画质预设。会覆盖下方各项的单独设置。");
        Zh("Max Level", "最高等级");
        Zh("Max army cap, +30% march speed", "军队上限提至最高，行军速度 +30%");
        Zh("Medium", "中");
        Zh("Menu, button, and HUD sounds.", "菜单、按钮及HUD的音效。");
        Zh("Mercenary", "佣兵");
        Zh("Mercenary gauntlets, polished only where coin is counted.", "佣兵的护手，只有数钱的地方才擦得锃亮。");
        Zh("Mid-tone luminance. Lift shadows or crush highlights.", "中间调亮度。可提亮暗部或压暗高光。");
        Zh("Militia", "民兵");
        Zh("Mission", "任务");
        Zh("Mission Board", "任务告示板");
        Zh("Mission Complete", "任务完成");
        Zh("Mission Failed", "任务失败");
        Zh("Missions", "任务");
        Zh("Monitor", "显示器");
        Zh("Monitor refresh rate target — only meaningful in Fullscreen.", "显示器目标刷新率——仅在全屏模式下生效。");
        Zh("Mossy Foothills", "苔藓丘陵");
        Zh("Motion Blur", "动态模糊");
        Zh("Mountain Vigil", "山巅守望");
        Zh("Mouse Sensitivity", "鼠标灵敏度");
        Zh("Mouse over any option to read what it does.", "将鼠标悬停在任意选项上，即可查看其作用。");
        Zh("Music", "音乐");
        Zh("Mute When Unfocused", "切到后台时静音");
        Zh("NEW GAME", "新游戏");
        Zh("New", "新");
        Zh("New Game", "新游戏");
        Zh("New Lore Entry", "新传说条目");
        Zh("New armor doesn't just increase your defense—it changes your appearance. Find gear worthy of a true lord.",
           "新护甲不仅能提升防御，还会改变你的外观。去寻找配得上真正领主的装备吧。");
        Zh("Next", "下一步");
        Zh("Night", "夜晚");
        Zh("No", "否");
        Zh("No new missions available right now.\nCheck back later.", "暂无新任务。\n请稍后再来查看。");
        Zh("No one remembers where the Wasteland came from. It swallowed up the light, tree after tree, hearth after hearth.",
           "没有人记得荒原从何而来。它吞噬了光——林木一棵接一棵，炉火一盏接一盏。");
        Zh("No scrolls recovered yet...", "尚未找到任何卷轴……");
        Zh("Normal", "普通");
        Zh("Not now, Elias.", "现在不行，埃利亚斯。");
        Zh("Novice", "新手");
        Zh("OBJECTIVE BEACON", "目标信标");
        Zh("OBJECTIVE_BUILD_STRUCTURES", "建造 {0} 座建筑");
        Zh("OBJECTIVE_COLLECT_CRYSTALS", "收集 {0} 颗水晶");
        Zh("OBJECTIVE_KILL_ENEMIES", "击败 {0} 名敌人");
        Zh("OBJECTIVE_SHORT_BUILD", "建造建筑");
        Zh("OBJECTIVE_SHORT_COLLECT", "收集水晶");
        Zh("OBJECTIVE_SHORT_KILL", "击败敌人");
        Zh("OBJECTIVE_SHORT_SURVIVE", "存活");
        Zh("OBJECTIVE_SURVIVE_MINUTES", "存活 {0} 分钟");
        Zh("OBJECTIVE_SURVIVE_MIN_SEC", "存活 {0} 分 {1} 秒");
        Zh("OBJECTIVE_SURVIVE_SECONDS", "存活 {0} 秒");
        Zh("OK", "确定");
        Zh("OPTIONS", "选项");
        Zh("Objective", "目标");
        Zh("Obsidian Crags", "黑曜石峭壁");
        Zh("Off", "关");
        Zh("Off / Sharp / Soft Low / Soft High. Biggest single-toggle performance lever.",
           "关 / 锐利 / 柔和（低）/ 柔和（高）。对性能影响最大的单项设置。");
        Zh("Officer's piece of the Wild Clans. Rune-etched for the Bear Spirit; its weight rewards a single, killing blow.",
           "蛮荒氏族军官的装备。刻有敬奉熊灵的符文；分量沉重，专为一击毙命而生。");
        Zh("Old Lumberyard", "旧伐木场");
        Zh("On", "开");
        Zh("Once upon a time, these forests breathed life. People cut wood, lit fires, and darkness stayed away.",
           "曾几何时，这片森林生机盎然。人们伐木、生火，黑暗不敢靠近。");
        Zh("Only the strongest and most ruthless rulers can unite the fractured Kingdom of Aethelgard. Will you be one of them?",
           "唯有最强大、最冷酷的统治者，才能统一四分五裂的艾瑟加德王国。你会是其中之一吗？");
        Zh("Open-faced helm of the Lowland Free Companies. The brow bears a healed crack.",
           "低地自由佣兵团的敞面盔。眉甲上留有一道修补过的裂痕。");
        Zh("Overall game volume — affects every channel.", "游戏整体音量——影响所有音频类别。");
        Zh("Overwrite?", "确定要覆盖吗？");
        Zh("Owned", "已拥有");
        Zh("PARRY", "招架！");
        Zh("PARRY WINDOW", "招架窗口");
        Zh("PASSIVE INCOME", "被动收益");
        Zh("PAUSED", "已暂停");
        Zh("PAUSE_TITLE", "已暂停");
        Zh("PERFECT DODGE", "完美闪避");
        Zh("PER_HOUR", "/小时");
        Zh("PLAY", "开始游戏");
        Zh("POST-FX", "后期特效");
        Zh("POWER", "战力");
        Zh("POWER SCORE", "战力");
        Zh("PRAYING", "祈祷中");
        Zh("PRESS START", "按下 START");
        Zh("PRESS_ANY_KEY", "按任意键继续");
        Zh("PREVIEW", "预览");
        Zh("PROMPT_ACTIVATE_ALTAR", "[F] 激活远古祭坛");
        Zh("PROMPT_DIG", "按住 [E] 挖掘");
        Zh("PROMPT_DIG_SPOIL", "按住 [E] 翻挖废石堆");
        Zh("PROMPT_ENTER_SHOP", "按 E 进入商店");
        Zh("PROMPT_EVACUATE", "按 E 撤离");
        Zh("PROMPT_EVACUATE_OR_STOW", "[E] 撤离   ·   [{0}] 将物资存放到马车上");
        Zh("PROMPT_INSPECT_BUILDING", "[F] 查看{0}");
        Zh("PROMPT_MOUNT_HORSE", "[E] 上马逃离");
        Zh("PROMPT_OPEN_BOARD", "按 E 打开告示板");
        Zh("PROMPT_OPEN_CHEST", "[E] 打开宝箱");
        Zh("PROMPT_OPEN_MAP", "[E] 打开地图");
        Zh("PROMPT_PET_CAT", "[E] 摸摸猫");
        Zh("PROMPT_PRAY", "按住 [E] 向圣石祈祷");
        Zh("PROMPT_READ_LETTER", "[E] 阅读信件");
        Zh("PROMPT_SEARCH_CAMP", "[E] 翻找遗留的物品");
        Zh("PROMPT_SEARCH_REMAINS", "按住 [E] 翻找他的遗物");
        Zh("PROMPT_SEARCH_WAGON", "按住 [E] 搜查破损的马车");
        Zh("PROMPT_STOWED", "已存放 {0} 份物资——即使倒下也不会丢失");
        Zh("PROMPT_STOW_NOTHING", "没有可存放的物资");
        Zh("PROMPT_TALK", "[E] 交谈");
        Zh("PROMPT_TALK_ELIAS", "[E] 与埃利亚斯交谈");
        Zh("PROMPT_TALK_STRANGER", "[E] 与陌生人交谈");
        Zh("PROMPT_TRADE", "[E] 交易");
        Zh("PROMPT_UPGRADE_ELIAS_FIRST", "<color=#FF4444>请先升级埃利亚斯的小屋！</color>");
        Zh("PUNISH", "惩戒！");
        Zh("PURIFY THE CORRUPTED TOTEMS", "净化被腐化的图腾");
        Zh("PURIFY TOTEM", "净化图腾");
        Zh("Paladin", "圣骑士");
        Zh("Paladin's chestplate. It hums faintly when corruption draws near.", "圣骑士的胸甲。腐化逼近时，它会发出微弱的嗡鸣。");
        Zh("Patched campaign leggings. Whatever they were paid, it bought one more season.",
           "打满补丁的征战护腿。不管当初领了多少军饷，总归又多撑了一季。");
        Zh("Per-object motion blur on fast movement. Off for clarity.", "快速移动时对单个物体施加动态模糊。关闭可让画面更清晰。");
        Zh("Perform a Glory Kill on a boss.", "对首领施展一次荣耀击杀。");
        Zh("Periodically save progress without prompting.", "定期自动保存进度，无需确认。");
        Zh("Photosensitivity Safe Mode", "光敏保护模式");
        Zh("Pick one of three upgrade cards each level. Hover for the effect, click to commit — your choice locks in for the run.",
           "每次升级时从三张强化卡中选择一张。悬停查看效果，点击确认——选定后本局内无法更改。");
        Zh("Pick one of three upgrade cards each level. Hover for the effect, click to commit.",
           "每次升级时从三张强化卡中选择一张。悬停查看效果，点击确认。");
        Zh("Pick units + a tactic. Ambush is fast + risky, Assault is balanced, Siege is slow + safer. Win chance updates live.",
           "选择兵种 + 战术。伏击：快速 + 高风险；强攻：攻守均衡；围攻：缓慢 + 更稳妥。胜率会实时更新。");
        Zh("Place", "放置");
        Zh("Plain leather belt of the foot militia. Bears a single dull buckle.", "民兵步卒的朴素皮带。只配了一枚黯淡的带扣。");
        Zh("Play", "开始游戏");
        Zh("Player", "玩家");
        Zh("Post Processing", "后期处理");
        Zh("Power", "战力");
        Zh("Power = your weapon + armor + meta. Regions show a Recommended Power. Below it: enemies hit harder. Above it: easier, lower XP.",
           "战力 = 武器 + 护甲 + 局外成长。每个区域都标有推荐战力。低于推荐值：敌人伤害更高；高于推荐值：难度降低，但获得的经验减少。");
        Zh("Power Level", "战力等级");
        Zh("Preset", "预设");
        Zh("Press <b>SPACE</b> to Skip", "按 <b>SPACE</b> 跳过");
        Zh("Press E to Enter Shop", "按 E 进入商店");
        Zh("Press E to Enter the Shop", "按 E 进入商店");
        Zh("Press E to Evacuate", "按 E 撤离");
        Zh("Press E to Open Board", "按 E 打开告示板");
        Zh("Press E to Return to Camp", "按 E 返回营地");
        Zh("Press Esc or Space to skip...", "按 Esc 或 Space 跳过……");
        Zh("Press SPACE to Continue", "按 SPACE 继续");
        Zh("Press SPACE to Skip", "按 SPACE 跳过");
        Zh("Press {0}", "按 {0}");
        Zh("Price", "价格");
        Zh("Primary", "主显示器");
        Zh("Produces <b>FOOD</b> per minute. Food is the rarest of the basic resources; upgrade the Cabin before high-tier builds.",
           "每分钟产出<b>食物</b>。食物是最稀缺的基础资源；建造高级建筑前，请先升级猎人小屋。");
        Zh("Produces <b>LOGS</b> per minute, stored in the Vault. Wood is the cheapest resource — but everything costs some.",
           "每分钟产出<b>木材</b>，存放于储藏库。木材是最廉价的资源——但任何建造都少不了它。");
        Zh("Pulled from the cellar of a torched farm in the Aethelgard ruins. Edge chipped, balance gone — but it still bites.",
           "从艾瑟加德废墟中一座被焚农庄的地窖里翻出来的。刃口崩缺，重心全失——但照样见血。");
        Zh("Purchase", "购买");
        Zh("Purify a roadside altar.", "净化一座路边祭坛。");
        Zh("QUALITY PRESET", "画质预设");
        Zh("QUIT", "退出");
        Zh("QUIT TO DESKTOP", "退出到桌面");
        Zh("Quick on/off cap. Use the FPS Cap dropdown in Video for exact values.",
           "快速开启/关闭帧率限制。如需设置具体数值，请使用“视频”中的帧率上限下拉菜单。");
        Zh("Quilted leggings cut for long marches. Easy to mend in the field.", "为长途行军裁制的绗缝护腿。在野外也很容易缝补。");
        Zh("Quit", "退出");
        Zh("Quit to Desktop", "退出到桌面");
        Zh("RANDOM", "随机");
        Zh("RARITY_COMMON", "普通");
        Zh("RARITY_EPIC", "史诗");
        Zh("RARITY_LEGENDARY", "传说");
        Zh("RARITY_RARE", "稀有");
        Zh("RARITY_UNCOMMON", "优秀");
        Zh("REACH THE HORSE BEFORE THEY KILL YOU!", "在被他们杀死之前冲到马匹旁！");
        Zh("READY", "准备就绪");
        Zh("RECAP_ELITES_BOSSES", "{0} 名精英，{1} 名首领");
        Zh("RECAP_LEVELS_GAINED", "本局 +{0}");
        Zh("RECAP_LINE", "作战 <b>{0}</b>  ·  击杀 <b>{1}</b>  ·  等级 <b>{2}</b>  ·  完美闪避 <b>{3}</b> 次");
        Zh("RECOMMENDED", "推荐");
        Zh("REFLECTED", "反弹");
        Zh("REGION CONQUERED", "区域已征服");
        Zh("REGION CONQUERED!", "区域已征服！");
        Zh("REGION REWARDS", "区域奖励");
        Zh("REGION_CAPTURED_STAMP", "已占领");
        Zh("REGION_CLEARED_1", "今夜，王国的烽火又亮了几分。");
        Zh("REGION_CLEARED_2", "苍白之王的名册上，又有一个名字重获自由。");
        Zh("REGION_CLEARED_3", "艾瑟加德记得被夺走的一切。艾瑟加德也记得被归还的一切。");
        Zh("REGION_INCOME", "各区域上缴的贡赋");
        Zh("REGION_INTRO_BONEFIELDS", "白骨原——苍白之王的先锋在此倒下。可他们从未停止重新站起。");
        Zh("REGION_INTRO_DEEP", "幽深之径——通往苍白之王城堡的道路。亡者在此往来不绝。");
        Zh("REGION_INTRO_FOREST", "维尔森林——昔日的王家猎场，如今却在喂养亡者。");
        Zh("REGION_INTRO_FROSTGATE", "霜门——踏入死地前的最后一座驿站。在这里生一堆火吧。你会用得上的。");
        Zh("REGION_INTRO_HIGHLANDS", "艾瑟加德高地——血誓在此立下，也在此破灭。");
        Zh("REGION_OPENED_STAMP", "已开放");
        Zh("REGION_UNKNOWN_LABEL", "???");
        Zh("RELIQUARY_HOLD", "封印正在重新闭合");
        Zh("RELIQUARY_LIGHT", "[E] 点亮封印——坚守此地 {0} 秒");
        Zh("RELIQUARY_OPENING", "正在破除封印——坚守阵地");
        Zh("RELIQUARY_PROMPT", "[E] 打开");
        Zh("RELIQUARY_SEALED", "封印中——仍有 {0} 名守护者");
        Zh("RELIQUARY_VIGIL", "坚守阵地——{0} 秒");
        Zh("RELIQUARY_VIGIL_LOST", "你已离开阵地——封印仍在等待");
        Zh("RESET DEFAULTS", "恢复默认");
        Zh("RESUME", "继续");
        Zh("REVEAL_ARMOUR_SUB", "{0} · {1} · 战力 {2}");
        Zh("RITUAL_BROKEN", "火光熄灭");
        Zh("RITUAL_CHANNEL", "正在点燃火盆");
        Zh("RITUAL_CLEANSED_BODY", "巨石归于沉寂。  +{0} 钻石");
        Zh("RITUAL_CLEANSED_TITLE", "诅咒破除");
        Zh("RITUAL_LIT", "已点燃火盆 {0}/{1}");
        Zh("RITUAL_PROMPT", "按住 [E] 点燃火盆（剩余 {0} 座）");
        Zh("ROGUE SKELETON", "骷髅盗贼");
        Zh("Raises your maximum Wood / Stone / Food capacity — otherwise resources overflow and cap at max.",
           "提升木材 / 石料 / 食物的存储上限——否则资源会在达到上限后溢出。");
        Zh("Raises your maximum Wood / Stone / Food capacity. Without enough capacity, passive income caps and starts wasting.",
           "提升木材 / 石料 / 食物的存储上限。容量不足时，被动收益会触顶并开始白白浪费。");
        Zh("Ranger", "游侠");
        Zh("Reach a 15-enemy Stack.", "叠层达到 15 层。");
        Zh("Reach a new level of camp efficiency. (0/5)", "让营地效率更上一层楼。（0/5）");
        Zh("Really quit to desktop?", "确定要退出到桌面吗？");
        Zh("Realtime shadows on minor lights (torches, candles).", "为次要光源（火把、蜡烛）启用实时阴影。");
        Zh("Reaver's Reward", "掠夺者之赏");
        Zh("Recolor highlights for color-vision deficiencies.", "为色觉障碍者重新调整高亮颜色。");
        Zh("Recommended Power", "推荐战力");
        Zh("Recover 5 lore scrolls.", "寻回 5 份传说卷轴。");
        Zh("Recovered from the King's tomb beneath Old Aethelgard. The steel is older than the kingdom and remembers every hand that has carried it.",
           "寻获于古艾瑟加德地下的国王陵墓。这块钢铁比王国还要古老，记得每一只曾握过它的手。");
        Zh("Red edge tint when health is critical. Disable to reduce visual noise.",
           "生命值危急时屏幕边缘泛红。关闭可减少视觉干扰。");
        Zh("Reduce Motion", "减少动态效果");
        Zh("Refresh Rate", "刷新率");
        Zh("Region", "区域");
        Zh("Region Cleared", "区域已肃清");
        Zh("Region cleared! Its neighbours are now Available. Chain conquests outward — the map opens as you go.",
           "区域已肃清！相邻区域现已变为可进攻。由此向外逐一征服——地图会随你的推进逐步展开。");
        Zh("Regions", "区域");
        Zh("Render Scale (%)", "渲染比例（%）");
        Zh("Render and output resolution. Lower for performance, higher for sharpness.",
           "渲染与输出分辨率。调低可提升性能，调高可提升清晰度。");
        Zh("Render subtitles on a translucent dark plate for readability.", "在字幕下方添加半透明深色底板，提升可读性。");
        Zh("Repair", "修理");
        Zh("Replace strobing flashes with steady glows.", "将频闪效果替换为稳定的光晕。");
        Zh("Required", "所需");
        Zh("Resolution", "分辨率");
        Zh("Respawn", "复活");
        Zh("Restart Run", "重新开局");
        Zh("Retreat is not cowardice. If a battle turns against you, it is better to Give Up and return to Camp than to perish in the woods.",
           "撤退并非怯懦。若战局于你不利，与其葬身林中，不如选择“放弃”，退回营地。");
        Zh("Retry", "重试");
        Zh("Return to Camp", "返回营地");
        Zh("Return to Menu", "返回主菜单");
        Zh("Return to the camp for the first time.", "首次返回营地。");
        Zh("Reward", "奖励");
        Zh("Rewards", "奖励");
        Zh("Rewards:", "奖励：");
        Zh("Roadside altars summon a mini-boss on activation. Defeat it for a diamond + XP bonus. Optional but tempting.",
           "激活路边的祭坛会召唤一名小首领。击败它可获得额外的钻石 + 经验奖励。并非必需，但很诱人。");
        Zh("Royal", "皇家");
        Zh("Royal chestplate of the King's Inner Guard. Lined with crimson, weighted for ceremony and killing.",
           "国王近卫军的皇家胸甲。内衬猩红，其分量既为典仪，也为杀戮。");
        Zh("Royal greaves, polished only when a king's eye might fall upon them.", "皇家护腿，只有在可能入国王法眼时才会被擦亮。");
        Zh("Royal leggings, the steel scoured by ash to a near-black sheen.", "皇家护腿，钢面经灰烬打磨，泛着近乎漆黑的光泽。");
        Zh("Ruined Tollkeep", "废弃税关");
        Zh("Rumble on impacts when using a gamepad.", "使用手柄时，受到冲击会触发震动。");
        Zh("Rusty Peasant Sword", "锈蚀的农夫剑");
        Zh("S E T T I N G S", "设 置");
        Zh("SAVE", "保存");
        Zh("SAVE & CLOSE", "保存并关闭");
        Zh("SAVE & CONTINUE", "保存并继续");
        Zh("SCOUT'S LODGE", "斥候小屋");
        Zh("SCOUT_CALL", "斥候：喂……你。这边。求你了。");
        Zh("SCOUT_COINS_POPUP", "斥候的钱袋：{0} 钻石");
        Zh("SCOUT_CONTINUE", "接着说。");
        Zh("SCOUT_GIVE", "给，吃吧。（{0} 食物）");
        Zh("SCOUT_LEAVE", "离开。");
        Zh("SCOUT_NOTHING", "我没什么能给你的。");
        Zh("SCOUT_PLEA", "斥候：天刚亮，亡者就夺走了我们的马车。我已经两天没吃东西了，这条腿也撑不住了。能分我一点吃的吗？");
        Zh("SCOUT_PLEA_AGAIN", "斥候：你回来了。……我不会再求第二次。除非你改主意了。");
        Zh("SCOUT_REFUSE", "我没有多余的。");
        Zh("SCOUT_REFUSED", "斥候：……那就走吧。这条路对谁都不留情。");
        Zh("SCOUT_TAKE_LETTER", "收下那封信。");
        Zh("SCOUT_THANKS_CACHE", "斥候：谢谢你。听着，遇袭之前我们把物资埋了起来，就在离这儿不远的地方。我给你标出来。趁亡者还没找到，快去取吧。");
        Zh("SCOUT_THANKS_COINS", "斥候：谢谢你。东西不多，但你收下吧。人都快饿死了，钱又有什么用。");
        Zh("SCOUT_THANKS_LETTER", "斥候：诸神在上……谢谢你。给，这是我替队长带着的信。他现在用不上了。总该有人读一读它。");
        Zh("SCOUT_THANKS_OK", "谢谢你。");
        Zh("SCOUT_UNDERSTOOD", "斥候：那就愿这条路待你比待我仁慈些。");
        Zh("SCOUT_WHO", "你是谁？");
        Zh("SCOUT_WHO_ANSWER", "斥候：北境守望队的斥候——或者说，守望队仅剩的人。我们原本在为营地勘测这条路。");
        Zh("SEARCHING", "搜寻中");
        Zh("SETTINGS", "设置");
        Zh("SETTINGS_AUTODETECT", "自动检测（推荐）");
        Zh("SETTINGS_COLORBLIND", "色盲模式");
        Zh("SETTINGS_DMG_POPUPS", "伤害数字");
        Zh("SETTINGS_LIMIT_FPS", "帧率限制为 60");
        Zh("SETTINGS_MASTER_VOLUME", "主音量");
        Zh("SETTINGS_MUSIC_VOLUME", "音乐");
        Zh("SETTINGS_QUALITY", "画质");
        Zh("SETTINGS_QUALITY_HIGH", "高");
        Zh("SETTINGS_QUALITY_LOW", "低");
        Zh("SETTINGS_QUALITY_MED", "中");
        Zh("SETTINGS_QUALITY_ULTRA", "极高");
        Zh("SETTINGS_SCREEN_SHAKE", "屏幕震动");
        Zh("SETTINGS_SENSITIVITY", "鼠标灵敏度");
        Zh("SETTINGS_SFX_VOLUME", "音效");
        Zh("SETTINGS_SHOW_FPS", "显示帧率");
        Zh("SETTINGS_SUBTITLES", "字幕");
        Zh("SETTINGS_SUBTITLE_SIZE", "字幕大小");
        Zh("SETTINGS_TAB_AUDIO", "音频");
        Zh("SETTINGS_TAB_CONTROLS", "操控");
        Zh("SETTINGS_TAB_GAMEPLAY", "游戏");
        Zh("SETTINGS_TAB_GRAPHICS", "画面");
        Zh("SETTINGS_TAB_LANG", "语言");
        Zh("SETTINGS_TIER_APPLIED", "画质已设为：{0}");
        Zh("SETTINGS_TIER_HIGH", "高");
        Zh("SETTINGS_TIER_LOW", "低");
        Zh("SETTINGS_TIER_MEDIUM", "中");
        Zh("SETTINGS_TIER_ULTRA", "极高");
        Zh("SETTINGS_TITLE", "设置");
        Zh("SHOP_BUY", "购买");
        Zh("SHOP_ITEM_LEVEL_TAG", "（等级 {0}/{1}）");
        Zh("SHOP_NEED_MORE_DIAMONDS", "还需 +{0} 钻石");
        Zh("SHOP_ROW_LEVEL", "等级 {0}/{1}");
        Zh("SHOP_SECTION_ARMOR", "护甲");
        Zh("SHOP_SECTION_WEAPONS", "武器");
        Zh("SHOP_TIER_0", "普通");
        Zh("SHOP_TIER_1", "精良");
        Zh("SHOP_TIER_2", "稀有");
        Zh("SHOP_TIER_3", "史诗");
        Zh("SHOP_TIER_4", "传说");
        Zh("SKELETON OVERLORD", "骷髅霸主");
        Zh("SLAY THE OVERLORD!", "斩杀霸主！");
        Zh("SMAA", "SMAA");
        Zh("STACK = enemies near you. At 15+ you start dealing multiplied damage. At 30+ you become a typhoon — but you also lose acceleration.",
           "叠层 = 你身边的敌人数量。达到 15+ 时，你的伤害开始成倍增加。达到 30+ 时，你将化作一股飓风——但也会失去加速能力。");
        Zh("STACK MULTIPLIER", "叠层倍率");
        Zh("STACK: {0}  |  x{1}", "叠层：{0}  |  x{1}");
        Zh("STAMINA", "体力");
        Zh("STAMINA COST", "体力消耗");
        Zh("START", "开始");
        Zh("START JOURNEY", "踏上征程");
        Zh("STEP_HELMET_BUY_BODY", "每升一级都要花费钻石，护甲提升永久生效——跨局保留。");
        Zh("STEP_HELMET_BUY_TITLE", "淬炼装备");
        Zh("STEP_HELMET_CATEGORY_BODY", "装备按部位分类。打开头盔一栏。");
        Zh("STEP_HELMET_CATEGORY_TITLE", "头盔");
        Zh("STEP_HELMET_DONE_BODY", "从今往后，每一局你都能穿上这件护甲。准备好了就返回营地吧。");
        Zh("STEP_HELMET_DONE_TITLE", "完成");
        Zh("STEP_HELMET_PICK_BODY", "选择一件查看属性。你已拥有的任何装备都可以淬炼。");
        Zh("STEP_HELMET_PICK_TITLE", "选择头盔");
        Zh("STONE", "石料");
        Zh("STORAGE VAULT", "储藏库");
        Zh("SUBTITLES", "字幕");
        Zh("SURVIVE THE SWARM!", "撑过尸潮！");
        Zh("Sanctified leggings. They never tire the knee, neither in prayer nor in charge.",
           "受过祝圣的护腿。无论跪地祈祷还是冲锋陷阵，都不会让膝盖疲惫。");
        Zh("Save", "保存");
        Zh("Save Game", "保存游戏");
        Zh("Save Slot", "存档位");
        Zh("Scale the HUD up to 150% for readability.", "将 HUD 最高放大至 150%，提升可读性。");
        Zh("Scene brightness multiplier. 1 = default.", "场景亮度倍率。1 = 默认。");
        Zh("Scout's Map", "斥候的地图");
        Zh("Scrap Run", "拾荒之行");
        Zh("Screen Shake", "屏幕震动");
        Zh("Sell", "出售");
        Zh("Send your first army on a campaign.", "首次派遣军队远征。");
        Zh("Settings", "设置");
        Zh("Shadow Distance", "阴影距离");
        Zh("Shadow Quality", "阴影质量");
        Zh("Sharp", "锐利");
        Zh("Sharp volcanic rocks tear at your boots. The undead here are infused with molten magic.",
           "锋利的火山岩撕扯着你的靴子。此地的不死者被灌注了熔岩魔力。");
        Zh("Shattered Bridge", "破碎之桥");
        Zh("Shield", "盾牌");
        Zh("Shop", "商店");
        Zh("Show FPS", "显示帧率");
        Zh("Show contextual hint popups when new mechanics appear.", "出现新机制时，弹出相应的情境提示。");
        Zh("Show floating damage numbers above enemies you hit.", "在被你击中的敌人上方显示浮动伤害数字。");
        Zh("Show on-screen text for dialogue and narration.", "为对话和旁白显示屏幕文字。");
        Zh("Siege", "围攻");
        Zh("Siege Might", "攻城之力");
        Zh("Silence the game when the window loses focus (Alt-Tab).", "窗口失去焦点时（如 Alt-Tab 切出）将游戏静音。");
        Zh("Silent scouts from the borderland forests. Devastating against unarmored conscripts and the pace-setters of any ambush.",
           "来自边境森林的无声斥候。对无甲的征召兵极具杀伤力，也是每一场伏击的急先锋。");
        Zh("Silent scouts from the borderland forests. Devastating against unarmoured conscripts and the pace-setters of any ambush.",
           "来自边境森林的无声斥候。对无甲的征召兵极具杀伤力，也是每一场伏击的急先锋。");
        Zh("Six minutes between you and Aethelgard's mercy. Stand.", "你与艾瑟加德的垂怜之间，只隔着六分钟。守住。");
        Zh("Six slots: Head, Chest, Arms, Belt, Legs, Feet. Mix tiers freely — Power Score sums every equipped piece.",
           "六个部位：头部、胸部、手臂、腰部、腿部、脚部。各品阶可自由混搭——战力为所有已装备部件之和。");
        Zh("Skeleton Cull", "清剿骷髅");
        Zh("Skip", "跳过");
        Zh("Skirmishers who peel back enemy lines.", "游击散兵，专门撕开敌军防线。");
        Zh("Slow knit, but knit it does. Health returns with every footfall.", "伤口愈合虽慢，却从未停歇。每走一步，生命便恢复一分。");
        Zh("Small", "小");
        Zh("Smooths jagged edges. FXAA cheap, SMAA balanced, TAA highest quality.",
           "平滑锯齿边缘。FXAA 开销最低，SMAA 较为均衡，TAA 画质最佳。");
        Zh("Smuggler's Cove", "走私者海湾");
        Zh("So take up your sword. The forest does not forgive the weak—but while the fire burns, we have a chance to reclaim what the darkness has taken.",
           "所以，拿起你的剑吧。森林不会宽恕弱者——但只要火焰未熄，我们就还有机会，夺回被黑暗吞没的一切。");
        Zh("Soft High", "柔和（高）");
        Zh("Soft Low", "柔和（低）");
        Zh("Soft glow around bright pixels.", "在明亮像素周围产生柔和光晕。");
        Zh("Soft shading in crevices and corners — adds depth, costs frames.",
           "在缝隙与角落添加柔和阴影——增强立体感，但会降低帧率。");
        Zh("Soulreader", "读魂者");
        Zh("Sound FX", "音效");
        Zh("Speed", "速度");
        Zh("Spend 500 diamonds in the Shop.", "在商店累计花费 500 钻石。");
        Zh("Spend diamonds in the Shop to level up your equipped weapon — bigger damage per swing.",
           "在商店花费钻石提升当前武器的等级——每次挥砍都能造成更高伤害。");
        Zh("Spend diamonds in the Shop to level up your equipped weapon. Each level scales damage, crit, and Power Score.",
           "在商店花费钻石提升当前武器的等级。每升一级，伤害、暴击与战力都会随之提升。");
        Zh("Spend diamonds to unlock and upgrade gear — the higher-tier sets need Storage Vault upgrades to unlock.",
           "花费钻石解锁并强化装备——更高品阶的套装需要先升级储藏库才能解锁。");
        Zh("Spend diamonds to unlock and upgrade gear. Higher tiers raise your Power Score, which gates the harder regions.",
           "花费钻石解锁并强化装备。更高品阶的装备能提升战力，而战力决定你能否挑战更难的区域。");
        Zh("Spend diamonds to unlock and upgrade weapons & armor. Higher tiers boost your Power Score, which gates harder regions.",
           "花费钻石解锁并强化武器与护甲。更高品阶的装备能提升战力，而战力决定你能否挑战更难的区域。");
        Zh("Spoken dialogue language for cutscenes and barks.", "过场动画与角色喊话所使用的配音语言。");
        Zh("Stamina", "体力");
        Zh("Stand on the corrupted totem and press <b>F</b> to purify it. A wave of enemies will spawn — survive to claim the region.",
           "站到被腐化的图腾上，按 <b>F</b> 将其净化。随后会涌出一波敌人——撑过去即可占领该区域。");
        Zh("Stand on the corrupted totem and press <b>F</b>. A wave will spawn — survive to purify it. Next totem unlocks afterward.",
           "站到被腐化的图腾上并按 <b>F</b>。随后会涌出一波敌人——撑过去即可将其净化。之后会解锁下一座图腾。");
        Zh("Standard militia helm. Light dents from drills, no real battle scars.",
           "制式民兵头盔。只有操练留下的浅浅凹痕，没有真正的战斗伤疤。");
        Zh("Start", "开始");
        Zh("Start Adventure!", "开始冒险！");
        Zh("Start new journey!", "开启新的征程！");
        Zh("Stats", "属性");
        Zh("Sticky-aim strength on gamepad. 0 = off, 1 = strong magnet.", "手柄辅助瞄准的吸附强度。0 = 关闭，1 = 强力吸附。");
        Zh("Stone", "石料");
        Zh("Stonefall Quarry", "落石采石场");
        Zh("Storm", "风暴");
        Zh("Stranger's Request", "陌生人的请求");
        Zh("Stranger: At the edge of the camp is the mysterious Shop. Use your Diamonds there to buy permanent meta-upgrades for your future runs.",
           "陌生人：营地边缘就是那家神秘的商店。在那里用钻石购买永久强化，让你之后的每一局都更强。");
        Zh("Stranger: Check the Notice Board over there. You can take on special missions to earn resources and valuable Diamonds.",
           "陌生人：去看看那边的告示板。你可以接取特殊任务，赚取资源和珍贵的钻石。");
        Zh("Stranger: Good job! Wait... do you hear that?", "陌生人：干得好！等等……你听到了吗？");
        Zh("Stranger: I need wood to fix the wheels. Gather 12 pieces, or we're not getting out of here alive!",
           "陌生人：我需要木材来修车轮。收集 12 块，不然我们谁都别想活着离开这儿！");
        Zh("Stranger: IT'S A WHOLE ARMY! THERE'S TOO MANY!", "陌生人：是一整支大军！太多了！");
        Zh("Stranger: RUN TO THE HORSE, NOW!!", "陌生人：快跑到马那儿去，快！！");
        Zh("Stranger: Thank the heavens you're here! My cart is busted and this forest is cursed.",
           "陌生人：谢天谢地，你可算来了！我的车坏了，这片森林受了诅咒。");
        Zh("Stranger: Up there is the Camp Stash. All the resources you manage to bring back from the forest are stored here safely.",
           "陌生人：上面那儿就是营地储备。你从森林里带回的所有资源，都会安全地存放在这里。");
        Zh("Stranger: Watch out! They're crawling from the dirt!", "陌生人：小心！它们正从土里爬出来！");
        Zh("Stranger: Welcome to your new Camp. This is your safe haven between dangerous journeys.",
           "陌生人：欢迎来到你的新营地。在一次次危险的征程之间，这里就是你的避风港。");
        Zh("Stranger: You can use those resources to rebuild this place. Walk up to a plot and hold [E]. Restored buildings will generate resources over time!",
           "陌生人：你可以用这些资源重建这里。走到建筑地块前，按住 [E]。修复好的建筑会随时间产出资源！");
        Zh("Strategist", "战略家");
        Zh("Subtitle Background", "字幕背景");
        Zh("Subtitle Size", "字幕大小");
        Zh("Subtitles", "字幕");
        Zh("Sunken Outpost", "沉没前哨");
        Zh("Supply Lines", "补给线");
        Zh("Survive the Skeletons", "在骷髅袭击中幸存");
        Zh("Sweep the south road. The traders will not pay tribute if they cannot reach us.",
           "肃清南边的道路。商人们若到不了我们这儿，就不会缴纳贡赋。");
        Zh("Sword", "剑");
        Zh("Synchronise rendering to monitor refresh. Eliminates tearing but adds input lag.",
           "使渲染与显示器刷新率同步。可消除画面撕裂，但会增加输入延迟。");
        Zh("TAA", "TAA");
        Zh("TAKE MISSION", "接取任务");
        Zh("TEXT", "文本");
        Zh("THE BLIGHTED WOODS", "腐疫之林");
        Zh("THE CURSE HAS BEEN LIFTED", "诅咒已解除");
        Zh("THE SHIELD IS DOWN — PURIFY THE TOTEM", "护盾已破——净化图腾");
        Zh("TIERS", "画质档位");
        Zh("TIME_MIN_SEC", "{0}分{1}秒");
        Zh("TIME_SEC", "{0}秒");
        Zh("TIP", "提示");
        Zh("TIP:", "提示：");
        Zh("TIP: red flash on an enemy = incoming attack. DASH (SHIFT) through it to dodge.",
           "提示：敌人身上闪红光 = 即将发动攻击。用冲刺（SHIFT）穿过攻击即可闪避。");
        Zh("TIP_LORE_1", "以太碎片若以奇数携带，便会低声吟唱。务必带偶数枚。");
        Zh("TIP_LORE_2", "一枚扔进骸骨狂潮的手雷，能炸死三十个东西。一枚扔向苍白之王的手雷，只能炸死一个人——但那或许就够了。");
        Zh("TIP_LORE_3", "骷髅在夜里会变得更强，因为亡者还记得自己曾经惧怕黎明。");
        Zh("TIP_LORE_4", "完美闪避不是避开攻击的一步，而是踏入攻击者节奏的一步。");
        Zh("TIP_LORE_5", "铸炉之母不收白银。她收的，是你失去之人的名字。");
        Zh("TIP_LORE_6", "图腾不是武器，是欠条。每一根，都是苍白之王欠我们的一笔债，要用他仆从的自由来偿还。");
        Zh("TIP_LORE_7", "若在林中听见孩童的笑声，别朝声音的方向看。去找那辆马车。");
        Zh("TIP_LORE_8", "守住防线，直到黎明。黎明总会再来。");
        Zh("TOAST_ACHIEVEMENT", "成就已解锁：{0}");
        Zh("TOAST_ALTAR_PURIFIED", "祭坛已净化！+◆{0}");
        Zh("TOAST_BUILDING_UPGRADED", "{0}已升级！");
        Zh("TOAST_LEVEL_UP", "等级 {0}");
        Zh("TOAST_LORE_FOUND", "新传说条目：{0}");
        Zh("TOAST_MISSION_DONE", "任务完成：{0}");
        Zh("TOAST_QUICKLOADED", "存档已读取");
        Zh("TOAST_QUICKSAVED", "游戏已保存");
        Zh("TOAST_REGION_CLEARED", "区域已征服：{0}");
        Zh("TRAVEL", "前往");
        Zh("TREASURE_AMBUSH", "宝藏有守卫！");
        Zh("TREASURE_SUB", "埋下它的人，再也没有回来取。");
        Zh("TREASURE_TITLE", "宝藏出土");
        Zh("TUTORIAL", "教程");
        Zh("TUTORIAL_TIP_DEFAULT", "提示");
        Zh("TUT_ALARM", "被发现了！快摆脱敌人视线");
        Zh("TUT_ALTAR", "可选小首领：掉落钻石和经验");
        Zh("TUT_ANCHORS", "摧毁锚点，解除护盾");
        Zh("TUT_ATTACK", "按住可连续挥砍");
        Zh("TUT_BARRACKS", "在兵营雇佣佣兵");
        Zh("TUT_BLOCK", "举盾格挡——看准时机即可招架");
        Zh("TUT_CAMP", "这是你的营地。可在建筑处查看或建造");
        Zh("TUT_CAPTION_DONE", "完成");
        Zh("TUT_CAPTION_STEP", "训练");
        Zh("TUT_CAPTION_TIP", "提示");
        Zh("TUT_DASH", "冲刺穿过敌人的攻击");
        Zh("TUT_DIAMONDS", "钻石可在商店中使用");
        Zh("TUT_ENCOUNTER", "全歼敌群——获得额外战利品");
        Zh("TUT_FIGHT_BACK", "反击");
        Zh("TUT_FIRST_REGION", "相邻区域现已开放");
        Zh("TUT_FLEE", "冲刺前往撤离点");
        Zh("TUT_FORGE", "铁匠铺可提升你的武器伤害");
        Zh("TUT_GATHER", "砍树获取木材");
        Zh("TUT_GLORY_KILL", "处决陷入硬直的首领");
        Zh("TUT_GRENADE", "按住瞄准，松开投掷");
        Zh("TUT_HUNTER", "猎人小屋产出食物");
        Zh("TUT_LEVELUP", "从三项强化中选择一项");
        Zh("TUT_LUMBER", "伐木小屋产出木材");
        Zh("TUT_MAP", "拖动平移，滚轮缩放");
        Zh("TUT_MERCHANT", "用你的收获换取本区域内的增益");
        Zh("TUT_MERC_LOST", "你的军队已覆没——雇佣新的部队");
        Zh("TUT_MERC_WON", "你的军队获胜——该区域归你了");
        Zh("TUT_MOVE", "移动");
        Zh("TUT_NIGHT_HUNT", "敌群正在追猎你：击杀头领，或撑到黎明");
        Zh("TUT_PERFECT_DODGE", "在闪光最亮时冲刺");
        Zh("TUT_PREBATTLE", "选择部队与战术");
        Zh("TUT_PURIFY_WAVE", "击败这一整波敌人");
        Zh("TUT_SHOP", "用钻石购买更好的装备");
        Zh("TUT_STACK", "身边敌人越多，伤害越高");
        Zh("TUT_TELEGRAPH", "红光闪烁——快闪避");
        Zh("TUT_TOTEM", "净化图腾");
        Zh("TUT_TREASURE", "找到标记地点，按住挖掘");
        Zh("TUT_VAULT", "储藏库可提升资源上限");
        Zh("TUT_XP", "水晶会填满你的经验条");
        Zh("Take Mission", "接取任务");
        Zh("Tell me more.", "愿闻其详。");
        Zh("Texture Quality", "纹理质量");
        Zh("Texture mip level. Low saves VRAM, Ultra gives sharpest surfaces.",
           "纹理的 Mip 级别。“低”可节省显存，“极高”可呈现最清晰的表面。");
        Zh("Thank you, Elias.", "谢谢你，埃利亚斯。");
        Zh("The Ashen Woods", "灰烬之林");
        Zh("The Barracks is open! Walk over and press F to hire mercenaries — they'll conquer regions for you.",
           "兵营已开放！走过去按 F 雇佣佣兵——他们会替你征服区域。");
        Zh("The Forge boosts your in-mission weapon damage by up to +15% at max level. Stacks with weapon tier.",
           "铁匠铺满级时，可使你在任务中的武器伤害最多提升 +15%。可与武器品阶加成叠加。");
        Zh("The Hunter's Cabin produces FOOD per minute — the rarest basic resource. Prioritise it before high-tier builds.",
           "猎人小屋每分钟产出食物——最稀缺的基础资源。建造高级建筑之前，应优先发展它。");
        Zh("The Kingdom of Aethelgard does not forgive mistakes. Always compare your Power with the Recommended Power of a region before venturing out.",
           "艾瑟加德王国容不得半点失误。出发之前，务必将你的战力与区域的推荐战力进行比较。");
        Zh("The Long Night", "漫漫长夜");
        Zh("The Lumberjack's Hut generates LOGS per minute. Cheapest resource but every build needs some.",
           "伐木小屋每分钟产出木材。这是最廉价的资源，但每项建造都离不开它。");
        Zh("The Poisoned Vein", "剧毒矿脉");
        Zh("The STACK counts enemies near you. At <b>15+</b> damage starts multiplying. At <b>30+</b> you become a typhoon — but you lose acceleration.",
           "叠层统计你身边的敌人数量。达到 <b>15+</b> 时，伤害开始成倍提升。达到 <b>30+</b> 时，你将化身台风——但会失去加速能力。");
        Zh("The Shopkeeper's Friend", "店主之友");
        Zh("The Storage Vault raises your max Wood / Stone / Food capacity. Upgrade it BEFORE big builds so nothing overflows.",
           "储藏库可提升木材 / 石料 / 食物的存储上限。进行大型建造之前务必先升级它，以免资源溢出。");
        Zh("The Throne Room", "王座厅");
        Zh("The Throne Taken", "王座易主");
        Zh("The aetherwells are bleeding. Reap what they leak before the corruption seals them.",
           "以太之泉正在流血。趁腐化将其封死之前，收割它们溢出的一切。");
        Zh("The air parts before you. Some blows pass through nothing.", "气流为你分开。有些攻击只会扑个空。");
        Zh("The border between the forest and the old kingdom. Heavily defended by skeleton guards.",
           "森林与旧王国的边界，由骷髅守卫重兵把守。");
        Zh("The crystals here glow with dark energy. The enemies are highly mutated and resilient.",
           "这里的水晶闪烁着黑暗能量。敌人高度变异，极其顽强。");
        Zh("The dead do not feel pain, but they can still be hacked to pieces. Keep your blade sharp.",
           "亡者不知疼痛，但照样可以被剁成碎块。磨利你的刀刃。");
        Zh("The dead do not rise on their own. They are raised. Sunlight is a small justice they suffer only until nightfall. When the world becomes fair to no one... they take what they always wanted. Another chance to feed.",
           "亡者不会自己站起来。是有人让它们站起来的。阳光是一点微不足道的公道，它们只需忍到入夜。当这世界对谁都不再公平……它们便会夺走一直渴望的东西：又一次进食的机会。");
        Zh("The dense, dark forests and steep cliffs of Aethelgard show no mercy to those who lose their focus.",
           "艾瑟加德茂密幽暗的森林与陡峭的悬崖，绝不会怜悯分心之人。");
        Zh("The final barrier. Only the strongest heroes with the sharpest blades stand a chance here.",
           "最后的屏障。唯有最强的英雄手持最利的刀刃，才有一线生机。");
        Zh("The forest begins to thin out, revealing rocky terrain. Stone is easier to find here.",
           "森林逐渐稀疏，露出遍布岩石的地貌。这里更容易找到石料。");
        Zh("The hammer drinks deeper. Bones break at half the effort.", "战锤饮得更深。碎骨只需一半力气。");
        Zh("The heart of the curse. Survival is a miracle. The rewards, however, are legendary.",
           "诅咒的核心。能活下来就是奇迹。不过，回报也堪称传奇。");
        Zh("The hollowed dead drift in waves now. Break the next one before it reaches the palisade.",
           "被掏空的亡者正一波波涌来。在下一波冲到木栅之前将其击溃。");
        Zh("The inner walls of the fortress. Elite guards patrol these ruins relentlessly.",
           "要塞的内墙。精英守卫在这片废墟中无休止地巡逻。");
        Zh("The last contract on the board. Hold the wall until the bells of dawn. Then live, if you can.",
           "告示板上的最后一份委托。守住城墙，直到黎明钟声响起。然后，如果可以的话，活下去。");
        Zh("The only way to the Dark Citadel. The defense here is brutal. Don't go without upgrading your forge.",
           "通往黑暗要塞的唯一道路。这里的防守极其残酷。不升级铁匠铺就别去。");
        Zh("The sky wept over us. Stars fell, turning into Aether Shards—the cooled grief of a long siege. If you listen closely, they sing the song of something that should not have been born. It seemed like the end. But...",
           "天空为我们哭泣。群星坠落，化作以太碎片——那是漫长围城后冷却的悲恸。若你仔细聆听，便能听见它们在吟唱某种本不该降生之物的歌。那看似就是终结。但是……");
        Zh("The staging ground for the undead army. Huge swarms of enemies will test your crowd control.",
           "不死者大军的集结地。庞大的敌群将考验你的控场能力。");
        Zh("The swing-arc tightens. More strikes per breath.", "挥砍的弧线更加紧凑。一息之间，出手更多。");
        Zh("The tall red pillar marks the next corrupted totem — visible across the whole region. Run toward it.",
           "高耸的红色光柱标示着下一个被腐化的图腾——整个区域都能看见。朝它跑去。");
        Zh("The totem is shielded by <b>corruption anchors</b>. Destroy every anchor to break the shield — only then can you purify the totem.",
           "图腾受到<b>腐化锚点</b>的护盾保护。摧毁所有锚点以打破护盾——之后才能净化图腾。");
        Zh("The trees here absorb the moonlight, making it dangerously dark. Beware of ambushes.",
           "这里的树木吞噬了月光，黑得令人不安。小心伏击。");
        Zh("The water supply for the citadel. It is completely corrupted. A grim and difficult battleground.",
           "要塞的水源，已被彻底腐化。一处阴森而艰险的战场。");
        Zh("The wind through this canyon sounds like screaming. The cursed souls here are relentless.",
           "穿过这道峡谷的风声犹如尖叫。这里被诅咒的亡魂永不停歇。");
        Zh("There are no items in this category yet.", "此类别中暂无物品。");
        Zh("There are no new contracts right now. Come back later.", "目前没有新的委托。稍后再来吧。");
        Zh("They say he was once a knight of our own banner. Struck down at the gates, he was woken by something... that crawled out of the moat. Now, he wears a crown of ash. And the Bone Tide... follows in his wake.",
           "据说他曾是我们麾下的一名骑士。他在城门前倒下，又被某种东西唤醒……某种从护城河里爬出来的东西。如今，他头戴灰烬之冠。而骸骨狂潮……紧随其后。");
        Zh("They say in Stonefall Quarry, undead miners still mindlessly swing their pickaxes. Stay on your guard.",
           "据说在落石采石场，不死的矿工仍在麻木地挥舞着镐头。务必保持警惕。");
        Zh("Thin the patrols circling the outer wood-line. Their bones rot what the loam should feed.",
           "削减在林地外缘游荡的巡逻队。它们的骸骨，正腐蚀着本该滋养草木的沃土。");
        Zh("Third-party licences: THIRD_PARTY_NOTICES.txt in the game folder.",
           "第三方许可：见游戏目录中的 THIRD_PARTY_NOTICES.txt。");
        Zh("This is the Barracks — press <b>F</b> to hire mercenaries. They conquer regions on the map for you while you raid others.",
           "这里是兵营——按 <b>F</b> 雇佣佣兵。在你突袭其他区域时，他们会替你征服地图上的区域。");
        Zh("This region is already purified — totems are silent. Small patrols remain for farming, but no boss waves.",
           "该区域已被净化——图腾已归于沉寂。仍有小股巡逻队可供刷取资源，但不会再有首领波次。");
        Zh("This scroll has not been recovered.", "尚未找到此卷轴。");
        Zh("Those who strike you bleed for the privilege.", "胆敢攻击你的人，将为此付出鲜血。");
        Zh("Three pillars. Stone, wood, and patience. The camp must endure.", "三根支柱：石料、木材与耐心。营地必须撑下去。");
        Zh("Three runners are crossing the bog. Hold here until the signal-fire lights.",
           "三名传令兵正在穿越沼泽。坚守此地，直到信号烽火燃起。");
        Zh("Toggle the on-screen frames-per-second counter.", "显示或隐藏屏幕上的帧率计数器。");
        Zh("Tournament gauntlets reissued for war. The fingerplates click softly with each step.",
           "原为比武打造的护手，如今重新配发上了战场。每走一步，指甲片都轻轻作响。");
        Zh("Toxic fog blankets the ground. You must move fast, strike hard, and leave quickly.",
           "毒雾笼罩大地。你必须快速移动、狠狠出击、迅速撤离。");
        Zh("Travel", "前往");
        Zh("Try again", "再试一次");
        Zh("Tutorial", "教程");
        Zh("Tutorial Hints", "教程提示");
        Zh("Twenty-four? That's madness.", "二十四个？这简直是疯了。");
        Zh("Two more structures, and the camp will hold a winter.", "再建两座建筑，营地就能撑过一个冬天。");
        Zh("UI", "界面");
        Zh("UI Scale", "界面缩放");
        Zh("UI_CANCEL", "取消");
        Zh("UI_CLOSE", "关闭");
        Zh("UI_CONFIRM", "确认");
        Zh("UI_QUIT_TO_CAMP", "返回营地");
        Zh("UI_RESUME", "继续");
        Zh("UI_SAVE_AND_CLOSE", "保存并关闭");
        Zh("UNITS", "兵种");
        Zh("UNKNOWN REGION", "未知区域");
        Zh("UPGRADE", "升级");
        Zh("UPGRADE BARRACKS", "升级兵营");
        Zh("UPGRADE COST", "升级费用");
        Zh("UPGRADE UNITS", "升级兵种");
        Zh("Ultra", "极高");
        Zh("Unequip", "卸下");
        Zh("Unlimited", "无限制");
        Zh("Unlocked", "已解锁");
        Zh("Unlocks Knight recruits", "解锁骑士招募");
        Zh("Unlocks Map Table (8 Regions)", "解锁地图桌（8 个区域）");
        Zh("Unlocks Ranger recruits", "解锁游侠招募");
        Zh("Unlocks Winter Map (24 Regions)", "解锁冬季地图（24 个区域）");
        Zh("Unlocks new recruit types", "解锁新的可招募兵种");
        Zh("Unlocks next 8 regions (16 Regions)", "解锁接下来的 8 个区域（共 16 个区域）");
        Zh("Untouchable", "不可触及");
        Zh("Upgrade", "升级");
        Zh("Upgrade BARRACKS", "升级兵营");
        Zh("Upgrade Elias's Lodge first!", "<color=#FF4444>请先升级埃利亚斯的小屋！</color>");
        Zh("Upgrade UNITS", "升级兵种");
        Zh("Upgrade for {0}", "花费 {0} 升级");
        Zh("Upgrade the Scout's Lodge to level 2.", "将斥候小屋升至 2 级。");
        Zh("Use WASD to move and the mouse to look around.", "使用 WASD 移动，用鼠标环顾四周。");
        Zh("V-Sync", "垂直同步");
        Zh("VIDEO", "画面");
        Zh("VISUAL AIDS", "视觉辅助");
        Zh("Vanguard March", "先锋行军");
        Zh("Veterans", "老兵云集");
        Zh("Victory", "胜利");
        Zh("Vitality Reserves", "生命储备");
        Zh("Voice", "语音");
        Zh("Voice Language", "语音语言");
        Zh("Volumetric Lighting", "体积光");
        Zh("WAGON_AMBUSH", "是诱饵！");
        Zh("WAGON_SUB", "驾车的人，再也用不上它了。");
        Zh("WAGON_TITLE", "破损马车的货物");
        Zh("WAGON_TRAP_SUB", "它们等错了人。");
        Zh("WAGON_TRAP_TITLE", "诱饵，照单全收");
        Zh("WARE_CHARM", "采集者护符（本区域内拾取范围扩大）");
        Zh("WARE_EXCHANGE", "用木材换取 {0} 钻石（倒下也不会丢失）");
        Zh("WARE_HEAL", "治疗药剂（恢复全部生命）");
        Zh("WARE_MAP", "藏宝图（标出一处埋藏的宝藏）");
        Zh("WARE_PADDING", "棉甲衬垫（本区域内受到的伤害 -10%）");
        Zh("WARE_WHETSTONE", "磨刀石（本区域内伤害 +15%）");
        Zh("WARRIOR SKELETON", "骷髅战士");
        Zh("BONE WOODSMAN", "骸骨伐木者");
        Zh("THICKET STALKER", "密林潜猎者");
        Zh("BANDIT BONE-CAPTAIN", "骸骨匪首");
        Zh("SHRINE WARDEN", "圣祠守卫");
        Zh("DROWNED SERGEANT", "溺亡军士");
        Zh("IRON SENTINEL", "钢铁哨卫");
        Zh("ABYSS HERALD", "深渊使者");
        Zh("ROYAL BONE GUARD", "王室骸骨卫士");
        Zh("WASD to move, mouse to look. Hold <b>SHIFT</b> to dash and slip past attacks.",
           "WASD 移动，鼠标控制视角。按住 <b>SHIFT</b> 冲刺，闪过敌人的攻击。");
        Zh("WEAPON UPGRADE", "武器强化");
        Zh("WOOD", "木材");
        Zh("WORLD MAP", "世界地图");
        Zh("Wait", "等待");
        Zh("Walk up to a tree and press Left Mouse Button to attack and gather wood.", "走到树旁，按鼠标左键攻击并采集木材。");
        Zh("Wardbreaker Sigil", "破障印记");
        Zh("Warlord's Camp", "军阀营地");
        Zh("Wave after wave, until the dawn breaks them. None pass the line.", "一波接一波，直到黎明将它们粉碎。谁也别想越过防线。");
        Zh("We'll take them back.", "我们会把它们夺回来。");
        Zh("Weapons", "武器");
        Zh("Welcome to camp — your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
           "欢迎来到营地——你的安全据点。走到建筑空位旁，按 <b>F</b> 查看或建造。在告示板接取任务。");
        Zh("What lurked in the darkness no longer sleeps. Now the forest is full of those who were once human.",
           "潜伏于黑暗中的东西已不再沉睡。如今，森林里遍布着那些曾经为人的存在。");
        Zh("When the Pale King first marched south... our chronicles ended mid-sentence. Aethelgard was a place where children could sleep without dreaming of teeth. But darkness... darkness always finds a crack.",
           "当苍白之王初次挥师南下……我们的编年史戛然而止，连最后一句都没能写完。艾瑟加德曾是孩子们能安然入睡、不会梦见獠牙的地方。但黑暗……黑暗总能找到裂缝。");
        Zh("When the blade bites true, it bites deeper.", "刀锋一旦切中要害，便会咬得更深。");
        Zh("Whetstone Rhythm", "砺刃节奏");
        Zh("Which display the game uses on multi-monitor setups.", "在多显示器配置下，游戏所使用的显示器。");
        Zh("Whispering Thicket", "低语灌木林");
        Zh("Wider FOV shows more peripheral vision but distorts edges. Default 75.",
           "视野越宽，周边可见范围越大，但画面边缘会产生畸变。默认 75。");
        Zh("Wildcrop Harvest", "野地收成");
        Zh("Win Probability", "胜率");
        Zh("Win an auto-battle with a Siege tactic.", "以围攻战术赢得一场自动战斗。");
        Zh("Wind-Touched", "御风者");
        Zh("Wind-stripped hills on the edge of the north, the last autumn before the snow. The dead here guard rich stores.",
           "北境边缘被狂风剥蚀的山丘，大雪降临前的最后一个秋天。这里的亡者守护着丰厚的储藏。");
        Zh("Window Mode", "窗口模式");
        Zh("Windowed", "窗口化");
        Zh("Wiping a whole patrol or camp drops a bonus loot cluster. Hunt encounters between totems to stack XP and diamonds.",
           "全歼一整支巡逻队或一座敌营，会掉落一堆额外战利品。在图腾之间猎杀遭遇的敌群，以积攒经验和钻石。");
        Zh("Withered Hills", "枯萎丘陵");
        Zh("Wood", "木材");
        Zh("World Map", "世界地图");
        Zh("World ambience — wind, fire, water.", "世界环境音——风声、火声与水声。");
        Zh("Worn boots that have walked from the Bone Coast to the Hollow Pass.", "一双破旧的靴子，曾从白骨海岸一路走到空洞隘口。");
        Zh("XP", "经验");
        Zh("XP Crystal", "经验水晶");
        Zh("XP SHARDS", "经验碎片");
        Zh("YOU DIED", "你死了");
        Zh("YOU HAVE FALLEN...", "<color=#8B0000>你倒下了……</color>");
        Zh("YOUR POWER", "你的战力");
        Zh("Yes", "是");
        Zh("You Died", "你死了");
        Zh("You already have 3 active missions.\nComplete them first!", "你已有 3 个进行中的任务。\n请先完成它们！");
        Zh("You can't kill them! Dash with SHIFT and reach the Extraction Point!",
           "你打不过它们！按 SHIFT 冲刺，赶到撤离点！");
        Zh("You hear the song each fallen soul carries. Learn faster.", "你听得见每个逝去之魂吟唱的歌。领悟更快。");
        Zh("You read where bone is brittle. Strikes find the weak point oftener.", "你看得出骨头哪里最脆。攻击更常命中弱点。");
        Zh("You slowly regenerate health over time during combat.", "战斗中你会随时间缓慢恢复生命。");
        Zh("You sure?\nAll journey progress will be lost", "确定吗？\n本次旅程的所有进度都将丢失");
        Zh("You've been spotted — a horn has gone up. Patrols are converging on your last known position. Break line of sight and move; the alarm lapses if they lose you.",
           "你被发现了——号角已经吹响。巡逻队正朝你最后出现的位置集结。摆脱敌人的视线并转移；一旦它们跟丢你，警报便会解除。");
        Zh("Your Camp is the only truly safe haven in all of Aethelgard. Return there to catch your breath by the fire.",
           "营地是整个艾瑟加德唯一真正安全的避风港。回到那里，在篝火旁喘口气吧。");
        Zh("Your army returned victorious! The region flips to Conquered, its neighbours unlock, and you can send new campaigns.",
           "你的军队凯旋！该区域变为“已征服”，相邻区域随之解锁，你可以发起新的远征。");
        Zh("Your army was defeated — fallen units are gone for good (permadeath). Hire replacements at the Barracks and try again.",
           "你的军队被击败了——阵亡的兵员一去不返（永久死亡）。前往兵营雇佣补充兵员，再试一次。");
        Zh("Your safe hub. Walk up to a building slot and press <b>F</b> to inspect or build. Pick missions at the Notice Board.",
           "你的安全据点。走到建筑空位旁，按 <b>F</b> 查看或建造。在告示板接取任务。");
        Zh("[E] Mount Horse & Escape", "[E] 上马逃离");
        Zh("[E] Open Map", "[E] 打开地图");
        Zh("[E] Pet Cat", "[E] 撸猫");
        Zh("[E] Read scroll", "[E] 阅读卷轴");
        Zh("[E] Talk to Elias", "[E] 与埃利亚斯交谈");
        Zh("[E] Talk to Stranger", "[E] 与陌生人交谈");
        Zh("[F] CLOSE", "[F] 关闭");
        Zh("[F] Close", "[F] 关闭");
        Zh("[F] EXECUTE", "[F] 处决");
        Zh("[F] PURIFY TOTEM", "[F] 净化图腾");
        Zh("[TIP] Enemies are attacking! Use Left Mouse Button to fight back and watch your health.",
           "[提示] 敌人来袭！用鼠标左键反击，注意你的生命值。");
        Zh("[TIP] Try to prioritize upgrading your Storage Vault early on, so you have enough space for all your hard-earned loot!",
           "[提示] 尽早优先升级储藏库，才有足够的空间存放你辛苦赚来的战利品！");
        Zh("[TIP] Walk up to a tree and press Left Mouse Button to attack and gather wood.",
           "[提示] 走到树旁，按鼠标左键攻击并采集木材。");
        Zh("[TIP] You can't kill them! Dash with SHIFT and reach the Extraction Point!",
           "[提示] 你打不过它们！按 SHIFT 冲刺，赶到撤离点！");
        Zh("© 2026 Horizon Games. All rights reserved.", "© 2026 Horizon Games。保留所有权利。");
    }
}
