using System.Collections.Generic;

// 界面文案的中英切换（**测试期临时设施**）。
//
// 项目铁律是"游戏文本英文、代码注释中文"，所以这里不是把英文改掉，而是加一层
// 显示边界的查表：Sim 与各系统照旧只产生英文，UI 在**显示的那一刻**过一次翻译。
//   · 翻回英文 = 把 UseChinese 改成 false，一个字段，不用回滚任何文案
//   · 查不到的键**原样回落英文**，所以漏译只是显示英文，绝不会显示空白或报错
//   · Sim 层不知道有这回事（它不能引用 UnityEngine，也不该管本地化）
//
// 发布前：UseChinese = false。这层可以整体删掉，删掉后所有调用点只剩英文原文。
public static class GameText
{
    /// <summary>测试期开中文。**发布前改回 false**。</summary>
    public static bool UseChinese = true;

    /// <summary>翻译一段文案；查不到就原样返回（漏译显示英文，不炸）。</summary>
    public static string T(string english)
    {
        if (!UseChinese || string.IsNullOrEmpty(english)) return english;
        return Zh.Map.TryGetValue(english, out string zh) ? zh : english;
    }

    /// <summary>带参数的文案：先翻译模板再填参数。模板里的占位符是 {0}/{1}…</summary>
    public static string F(string englishFormat, params object[] args)
    {
        string template = T(englishFormat);
        return args == null || args.Length == 0 ? template : string.Format(template, args);
    }

    /// <summary>查表。**重复键忽略而不是抛异常**。
    ///
    /// 为什么不直接用 `Dictionary` 的集合初始化器（原来的写法）：重复键会让
    /// 静态构造函数抛 ArgumentException，而这是**静态**构造函数——它一炸，
    /// GameText 整个类型永久损坏，之后每一次 T() 都抛，于是**整个界面消失**。
    /// 真实发生过：加了一条已存在的 "RENOVATE"，游戏里 UI 全没了。
    /// **一个漏译键的爆炸半径不该是整个界面。**
    ///
    /// 集合初始化器调用的是 `Add(k, v)`，所以换一个"重复就记下来并忽略"的容器
    /// 就够了，下面 280 行词条一个字都不用改。重复本身由 GameTextTest 挡在
    /// 运行之前——这里只是保证"万一漏了也不至于全灭"。</summary>
    /// <summary>C# 的集合初始化器要求这个类型实现 IEnumerable（只要求"存在"，
    /// 编译器并不调用它），并有一个匹配的 Add——所以下面 280 行 `{ "a", "b" }`
    /// 走的就是这个 Add。</summary>
    private sealed class Table : System.Collections.IEnumerable
    {
        public readonly Dictionary<string, string> Map = new Dictionary<string, string>();
        public readonly List<string> Duplicates = new List<string>();

        public void Add(string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (Map.ContainsKey(key)) { Duplicates.Add(key); return; }
            Map[key] = value;
        }

        public System.Collections.IEnumerator GetEnumerator() => Map.GetEnumerator();
    }

    /// <summary>重复键清单（测试用：应当为空）。</summary>
    public static IReadOnlyList<string> DuplicateKeys() => Zh.Duplicates;

    /// <summary>词条总数（测试用）。</summary>
    public static int EntryCount => Zh.Map.Count;

    /// <summary>全部词条（测试用：校对占位符数量是否一致）。</summary>
    public static IEnumerable<KeyValuePair<string, string>> AllPairs() => Zh.Map;

    // 键 = 英文原文。顺序按界面分区排，方便对照着校对。
    private static readonly Table Zh = new Table
    {
        // ── 顶栏 ──────────────────────────────────────────────────────────────
        { "DAY {0}   {1}   {2}", "第 {0} 天   {1}   {2}" },
        { "CASH ${0}   SAFEBOX ${1}/{2}", "现金 ${0}   保险箱 ${1}/{2}" },
        { "   SPILLED ${0}", "   溢出 ${0}" },
        { "   DEBT ${0}", "   欠款 ${0}" },
        { "{0}*   TONIGHT {1} taken   {2} clean now   {3} to clean   {4} broken   {5} derelict   MAT {6}/{7}",
          "{0}★   今晚 {1}   干净 {2}   待清 {3}   坏封 {4}   破败 {5}   材料 {6}/{7}" },
        { "SOLD OUT on night(s) {0} - that is where the refusals come from.",
          "第 {0} 晚已订满 —— 拒单就是从这儿来的。" },
        { "The warehouse only has room for {0} more. Space: {1}/{2}.", "仓库只装得下 {0} 份了。占用：{1}/{2}。" },

        // ── 页签与时间控制 ────────────────────────────────────────────────────
        // 世界场景的底部抽屉
        { "OPEN THE DESK", "打开操作台" },
        { "HIDE THE DESK", "收起操作台" },
        { "STATUS", "概况" },
        { "PRICING", "定价" },
        { "STAFF", "人员" },
        { "RENOVATE", "装修" },
        { "ROOMS", "客房" },
        { "SKIP TO NEXT PHASE", "跳到下一时段" },

        // 时段名（PhaseScheduler.Label）
        { "CHECKOUT RUSH", "退房高峰" },
        { "MIDDAY - catch up on rooms", "午间 — 追清客房" },
        { "CHECK-IN RUSH", "入住高峰" },
        { "EVENING - winding down", "夜间 — 收尾" },
        { "CLOSING THE BOOKS", "打烊结账" },

        // ── 晨报 ──────────────────────────────────────────────────────────────
        { "YESTERDAY  (day {0})", "昨日结算（第 {0} 天）" },
        { "Gross taken          ${0}", "毛收入            ${0}" },
        { "Into the safebox     ${0}", "入保险箱          ${0}" },
        { "Spilled (65% back)   ${0}", "溢出（找回 65%）  ${0}" },
        { "Covered from cash    ${0}", "从现金垫付        ${0}" },
        { "Payroll: everybody got paid.", "工资：全员发清。" },
        { "PAYROLL SHORT by ${0}. They noticed.", "欠薪 ${0}。员工都记着。" },
        { "Checked in {0}, turned away {1}, queue cost {2} min",
          "入住 {0} 人，劝走 {1} 人，排队共耗 {2} 分钟" },
        { "Commission ${0}   Cancelled {1}   No-shows {2}",
          "渠道佣金 ${0}   取消 {1} 单   未到店 {2} 人" },
{ "TURNED DOWN {0} BOOKINGS - night {1} is already full.",
          "有 {0} 单接不下来 —— 第 {1} 晚已经订满了。" },
        { "TURNED DOWN {0} BOOKINGS - nights {1}-{2} are already full ({3} nights).",
          "有 {0} 单接不下来 —— 第 {1} 到 {2} 晚已经订满（共 {3} 晚）。" },
        { "TURNED DOWN {0} BOOKINGS - they wanted bands you do not offer.",
          "有 {0} 单接不下来 —— 他们要的档位你没有挂出来。" },
        { "Rating {0}*   Debt ${1}", "评分 {0}★   欠款 ${1}" },
        { "Rating {0}*", "评分 {0}★" },
        // 声誉明细：今天为什么涨/为什么掉
        { "No guests rated you yesterday.", "昨天没有客人给出评价。" },
        { "  DOWN  {0}   {1}  (x{2})", "  掉分  {0}   {1}（{2} 次）" },
        { "  UP    {0}   +{1}  (x{2})", "  加分  {0}   +{1}（{2} 次）" },
        { "Priced above market", "定价高于市场" },
        { "What you promised vs delivered", "挂牌承诺 vs 实际交付" },
        { "Guests' own standards", "客人自己的标准" },
        { "Queue at the desk", "前台排队" },
            { "Personal welcome", "经理亲自接待" },
        { "Rooms sold unchecked", "没验房就上架" },
        { "Furniture they liked", "家具对上口味" },
        { "Refunds refused", "退款被拒" },
        { "Refunds left hanging", "退款拖着没处理" },
        { "Overbooked guests sent away", "超售客被赶走" },
        { "Overbooked guests paid off", "超售客赔钱送走" },
        { "Overbooked guests upgraded", "超售客升级安顿" },
        { "COLLECT ${0}", "收走 ${0}" },
        { "SALVAGE ${0} (65%)", "抢救 ${0}（65%）" },
        { "Collected ${0}.", "收走了 ${0}。" },
        { "Salvaged ${0} of the cash that wouldn't fit.", "抢救回装不下的 ${0}。" },
        { "OPEN THE DOORS", "开门营业" },

        // 退款申请
        { "REFUND DEMANDS ({0})", "退款申请（{0}）" },
        { "REFUND ${0}", "退款 ${0}" },
        { "REFUSE", "拒绝" },
        { "Refunded. Reputation intact.", "已退款。口碑保住了。" },
        { "Nothing left to dig out. Every room is in the rotation.", "没有要挖的了——每间房都进了循环。" },
        { "R{0}", "{0} 房" },
        { "{0} more trips to go", "还要跑 {0} 趟" },
        { "R{0} left half-dug. That work is wasted.", "{0} 房挖了一半就丢下了，那些活白干了。" },
        { "Nothing to cancel.", "没什么可取消的。" },
        { "WRECKED", "已塌毁" },
        { "Tap a room in the hotel, then come back here to work on it.", "先在楼里点一间房，再回到这一页对它动手。" },
        { "Room {0} is a building site. Nothing to decide until it is done.", "{0} 房正在施工。完工之前没什么要决定的。" },
        { "DERELICT - two ways in", "破败房 —— 两条路" },
        { "Housekeeping is digging it out - {0} more trips to go.", "客房部正在挖它——还要跑 {0} 趟。" },
        { "STOP CLEARING - the trips already walked are wasted", "停止清理 —— 已经跑过的趟数就白费了" },
        { "CLEAR IT OUT - free, {0} housekeeping trips", "清理出来 —— 不花钱，客房部跑 {0} 趟" },
        { "START - ${0}, {1} materials, shut {2} days", "开工 —— ${0}，{1} 份材料，关房 {2} 天" },
        { "BROKEN FURNITURE", "家具坏了" },
        { "Nothing broken in here after all.", "这里其实没有坏的东西。" },
        { "A handyman is on it - {0} day(s) left.", "师傅在修了——还剩 {0} 天。" },
        { "REPAIR - ${0}, {1} day(s)", "维修 —— ${0}，{1} 天" },
        { "DUCT TAPE - free, sellable, broken again tomorrow", "糊胶带 —— 免费，能卖，明天照坏" },
        { "{0} room(s) at once - bulk is cheaper and slower", "一次做 {0} 间 —— 批量更省钱，但更慢" },
        { "Materials {0}/{1} in the warehouse", "仓库里的材料 {0}/{1}" },
        { "BUY 10 MATERIALS - ${0}", "买 10 份材料 —— ${0}" },
        { "Building work in progress.", "正在施工。" },
        { "SAVES", "存档" },
        { "SLOT {0}", "{0} 号槽" },
        { "SAVE HERE", "存到这里" },
        { "OVERWRITE", "覆盖" },
        { "LOAD", "读取" },
        { "(empty)", "（空）" },
        { "empty", "空槽" },
        { "day {0}   ${1}   {2}*", "第 {0} 天   ${1}   {2}★" },
        { "Saved into slot {0}.", "已存入 {0} 号槽。" },
        { "That slot is empty.", "那个槽是空的。" },
        { "No save system in this scene.", "这个场景里没有存档系统。" },
        { "CLOSE", "关闭" },
        { "READY", "可售" },
        { "IN USE", "在住" },
        { "DIRTY", "待打扫" },
        { "CLEANING", "正在打扫" },
        { "TO INSPECT", "待验房" },
        { "BROKEN", "家具坏了" },
        { "DERELICT", "破败" },
        { "Tap a room in the hotel to work on it.", "在楼里点一间房，就能对它动手。" },
        { "ROOM {0} - {1}   [{2}]", "{0} 房 — {1}   [{2}]" },
        { "or {0} - ${1}, {2} materials, {3} days", "或者 {0} — ${1}，{2} 份材料，{3} 天" },
        { "R{0} is a building site now.", "{0} 房现在是工地了。" },
        { "RENOVATE R{0} - {1}", "装修 {0} 房 — {1}" },
        { "R{0} is shut for the works.", "{0} 房因施工关闭。" },
        { "That one's wrecked. Buy a new one - or tape it and pray.", "那件已经塌了，修不了。买新的——或者糊上胶带祈祷。" },
        { "ABOUT TO GIVE WAY", "快塌了" },
        { "BREAKS CONSTANTLY", "老是坏" },
        { "worn but fine", "有点旧但还行" },
        { "solid", "结实" },
        { "...and {0} more broken pieces.", "……还有 {0} 件坏的。" },
        { "{0} in room {1}: {2} day(s) of work. It will only come back as good as it is old.", "{1} 房的{0}：要修 {2} 天。修好也只能到它剩下的寿命那么好。" },
        { "PAYROLL  ${0} owed, payday in {1} day(s)", "工资  待付 ${0}，还有 {1} 天到发薪日" },
        { "PAYROLL  ${0} owed today", "工资  今天要付 ${0}" },
        { "PAY WAGES ${0}", "发工资 ${0}" },
        { "Paid ${0}. They can eat this week.", "付了 ${0}。这周他们有饭吃了。" },
        { "Only managed ${0}. Still ${1} short - they noticed.", "只凑出 ${0}，还差 ${1}——他们注意到了。" },
        { "SWITCH TO DAILY", "改成日付" },
        { "SWITCH TO WEEKLY", "改成周付" },
        { "Paying daily from now on.", "从现在起按日付。" },
        { "Weekly it is. Keep the cash - and the risk.", "那就周付。现金留在手上——风险也一样。" },
        { "PAY THE BANK ${0}", "还银行 ${0}" },
        { "DEBT ${0}   credit {1}/100 - {2}", "债务 ${0}   信用 {1}/100 — {2}" },
        { "Miss a payment -20, pay on time +10. Credit only limits new loans.", "不还款 -20，按时还 +10。信用只影响能借多少新钱。" },
        { "Bank paid for today. Credit will tick up tomorrow.", "今天的银行已经还了。信用明天会涨回来一点。" },
        { "GOOD - borrow what you need", "良好——想借多少借多少" },
        { "SHAKY - smaller loans only", "存疑——只能借小额" },
        { "BAD - they barely lend at all", "很差——他们几乎不肯借" },
        { "BLACKLISTED - no new loans (keep trading your way out)", "已拉黑——借不到新钱（靠经营自己爬出来）" },
        { "Paid the bank ${0}. Interest keeps running anyway.", "还了银行 ${0}。利息照样在涨。" },
        { "Not a cent to spare. The bank will remember.", "一分钱都挤不出来。银行会记着的。" },
        { "Nothing due today - but the interest never sleeps.", "今天没有要还的——但利息从不睡觉。" },
        { "NIGHT DESK  {0} on nights (+50% pay)  -  tap to change", "夜班前台  {0} 人值夜（工资 +50%）— 点这里调整" },
        { "Night desk set to {0}. Takes effect tomorrow morning.", "夜班定为 {0} 人。明早开始生效。" },
        { "Night desk can take {0} late arrivals; the rest find a locked door.", "夜班能接 {0} 位深夜到店的客人，多出来的会吃闭门羹。" },
        { "Nobody on nights: guests still queuing at 22:00 are lost and angry.", "没人值夜：22:00 还在排队的客人会白白流失，而且很生气。" },
        { "On duty {0}/{1} by day, {2} on nights   wages today ${3}{4}", "白班在岗 {0}/{1}，夜班 {2} 人   今日工资 ${3}{4}" },
        { "  (WEEKEND +30%)", "  （周末 +30%）" },
        { "NIGHT DESK took in {0} late arrival(s) - rooms you'd have lost.", "夜班前台接下了 {0} 位深夜到店的客人——这些房本来是白丢的。" },
        { "{0} guest(s) found a locked door at night. They wrote about it.", "{0} 位客人深夜到店发现门锁着。他们写了评价。" },
        { "DUG OUT {0} room(s) - now filthy, housekeeping takes over.", "挖出了 {0} 间房——现在很脏，交给客房部了。" },
        { "CLEAR OUT R{0} (free - costs housekeeping time)", "清理 {0} 房（不花钱，占客房部工时）" },
        { "R{0}: cobwebs and rubbish. Takes about {1} trips.", "{0} 房：蜘蛛网和垃圾。大约要跑 {1} 趟。" },
        { "Housekeeping digs these out when no room needs turning over.", "没有脏房要周转时，客房部就来挖这些。" },
        { "X", "取消" },
        { "FRONT DESK UNMANNED - {0} guests waiting, nobody checking them in.", "前台无人值守——{0} 位客人在排队，没人给他们办入住。" },
        { "FRONT DESK UNMANNED - hire a receptionist or nobody gets a room.", "前台无人值守——雇一个前台，否则谁也住不进来。" },
        { "FRONT DESK        {0} on duty   {1}/h   queue {2}", "前台        在岗 {0} 人   每小时 {1} 个   排队 {2}" },
        { "Refund is ${0} and you have ${1}. Collect the safebox or refuse.", "退款要 ${0}，你手上只有 ${1}。先收保险箱，或者拒绝。" },
        { "Refused. They are writing a review as we speak.", "拒了。他现在就在写评价。" },

        // ── 当日概况 ──────────────────────────────────────────────────────────
        { "TODAY", "今日" },
        { "Expected arrivals   {0}   ({1} booked + {2} walk-in)",
          "预计到店   {0} 人（预订 {1} + 上门 {2}）" },
        { "Checked in          {0}", "已入住     {0} 人" },
        { "Turned away         {0}   (no clean room)", "劝走       {0} 人（无干净客房）" },
        { "Checkouts booked    {0}   (${1})", "退房结算   {0} 间（${1}）" },
        { "Flawed rooms sold   {0}   (no inspector on duty?)", "带瑕疵售出 {0} 间（没验房员在班？）" },
        { "Staff working       {0} hsk, morale {1}", "在岗       {0} 名客房，士气 {1}" },
        // 入住日历（玩家点名要的 "6/10"）。今晚那一格的分子含上门客，
        // 后面几格只有预订——两种口径，所以第一格标 TONIGHT 而不是日号
        { "TONIGHT             {0}   ({1} taken for tonight, {2} still to sell)",
          "今晚                {0}   （今晚已订出 {1} 间，还能卖 {2} 间）" },
        { "THE WEEK AHEAD   sold / rooms   ({0}% booked, {1} night(s) full)",
          "未来一周   已售 / 总数   （入住率 {0}%，{1} 晚订满）" },
        { "TONIGHT", "今晚" },
        // 日历格只有 ~50px 宽，字号 9——"第5天 周末"会被切掉，所以省掉"第/天"
        { "D{0} W", "{0}日 周末" },
        { "D{0}", "{0}日" },
        { "+{0}!", "超{0}!" },
        // 客房部进度 + 不可售房的原因拆分
        { "HOUSEKEEPING  done {0}   cleaning {1}   waiting {2}   to inspect {3}",
          "客房部  已清 {0}   在清 {1}   待清 {2}   待验 {3}" },
        { "  in progress: {0}", "  正在打扫：{0}" },
        { "  nobody is cleaning - off shift, slacking, or nobody hired",
          "  没人在打扫 —— 下班了、在摸鱼，或者根本没雇人" },
        { "UNSELLABLE    renovating {0}   broken {1}   derelict {2}   (sellable {3})",
          "不可售    装修中 {0}   家具坏 {1}   破败 {2}   （可售 {3}）" },
        { "CLEAR A DERELICT ROOM  (${0})", "清理一间破败房（${0}）" },
        { "Room {0} is back in service. It needs cleaning.", "{0} 号房重新启用。需要打扫。" },

        // ── 超售三选一 ────────────────────────────────────────────────────────
        { "OVERBOOKED - {0} guest(s) with a room you don't have",
          "超售 — 有 {0} 位客人订了你没有的房" },
        { "Booked {0} at ${1}. Waited {2} min.", "订的是 {0} 档、${1}。已等 {2} 分钟。" },
        { "UPGRADE THEM", "升级换房" },
        { "NOTHING FREE YET", "暂无空房" },
        { "PAY THEM OFF (${0})", "赔钱送走（${0}）" },
        { "SEND THEM AWAY (free, they will write about it)", "直接赶走（不花钱，但他会写出去）" },
        { "Upgraded at the old price. They are thrilled.", "按原价升级了。客人乐开了花。" },
        { "Paid for a room down the road. Expensive apology.", "掏钱把他安排到隔街那家。道歉很贵。" },
        { "They left. Loudly.", "他走了。走得很响。" },
        { "Still nothing free to put them in.", "还是腾不出房安顿他。" },
        { "Nobody's waiting on that.", "没有这位客人在等。" },
        { "Compensation is ${0} and you have ${1}.", "赔偿要 ${0}，你只有 ${1}。" },

        // ── 定价 ──────────────────────────────────────────────────────────────
        { "PRICING - pick a strategy, not a spreadsheet", "定价 — 选策略，不填表格" },
        { "Tonight: ${0} old / ${1} basic / ${2} better", "今晚：老房 ${0} / 标准 ${1} / 优质 ${2}" },
        { "   (weekend)", "   （周末）" },
        // 定价模板名（PricingPolicy.LabelOf）——键必须与源码里的英文**逐字一致**，
        // 我第一版是凭印象写的，七条全对不上；靠"把渲染结果整屏打出来"才发现（漏译只显示英文，不报错）
        { "CLEARANCE - fill every room, whoever shows up", "清仓价 — 有人就住，来者不拒" },
        { "CONSERVATIVE - play it safe", "保守价 — 稳妥为上" },
        { "MARKET - the going rate", "市场价 — 行价" },
        { "SQUEEZE - charge what the sign says you're worth", "榨利润 — 按你挂的牌子收钱" },

        // ── 人员 ──────────────────────────────────────────────────────────────
        { "STAFF - cheap shifts show up in the reviews", "人员 — 抠班次会写在评价里" },
        { "On duty {0}/{1}   wages today ${2}", "在班 {0}/{1}   今日工资 ${2}" },
        { "Clean capacity {0}/h   check-ins {1}/h", "清洁能力 {0} 间/时   前台 {1} 人/时" },
        { "HIRE A HOUSEKEEPER  ($200 signing)", "雇一名客房（签约费 $200）" },
        { "HIRE AN INSPECTOR  ($250 signing)", "雇一名验房员（签约费 $250）" },
        { "Hired. They start immediately.", "雇好了。马上上岗。" },
        { "An inspector. Rooms will go on sale slower, but clean.", "验房员到位。上架变慢，但房是干净的。" },
        { "Not enough cash. Collect the safebox first.", "现金不够。先去收保险箱。" },
        { "Not enough cash.", "现金不够。" },
        { "Reception", "前台" },
        { "Housekeeper", "客房" },
        { "Inspector", "验房员" },
        // 排班档（ShiftPlan.LabelOf）
        { "SKELETON - somebody has to open the door", "骨架班 — 总得有人来开门" },
        { "LEAN - cheap, and it shows", "精简班 — 省钱，而且看得出来" },
        { "NORMAL - the sane amount", "正常班 — 正常人手" },
        { "FULL - everybody in", "全员班 — 所有人都在" },

        // ── 客房 / 家具 ───────────────────────────────────────────────────────
        { "ROOMS - what you charge vs what you deliver", "客房 — 你收多少 vs 你给多少" },
        { "Price band for the whole hotel (what you claim it is):", "全店挂牌档（你声称它有多好）：" },
        { "Every room is now listed as {0}. Guests will judge.", "全店已挂为 {0} 档。客人会自己判断。" },
        { "Delivered {0}  vs  promised {1}   gap {2}", "实际交付 {0}  vs  挂牌承诺 {1}   差值 {2}" },
        { "Guests are getting more than they paid for. Good reviews, less cash.",
          "客人拿到的比付的多。好评多了，钱少了。" },
        { "Slightly oversold. Tolerable.", "略微虚报。还能忍。" },
        { "OVERSOLD. Expect refund demands.", "虚报过头了。等着收退款申请吧。" },
        { "Furniture: {0} pieces, avg newness {1}, {2} broken", "家具：{0} 件，平均崭新度 {1}，{2} 件损坏" },
        { "FIX ${0}", "维修 ${0}" },
        { " [being fixed, {0}d]", "（维修中，还需 {0} 天）" },
        { "{0} in room {1}: {2} day(s) of work.", "{1} 号房的{0}：需要 {2} 天工期。" },
        { "...and {0} more", "……还有 {0} 件" },
        { "TAPE", "糊胶带" },
        { "Taped up room {0}. Sellable, ugly, and broken again tomorrow.",
          "{0} 号房糊上了。能卖，但难看，明天照坏。" },
        { "It's already held together with tape.", "这件已经在靠胶带撑着了。" },
        { "Nothing to fix there.", "那儿没有要修的东西。" },
        { "That one works fine.", "这件好着呢。" },
        { "Someone's already on it.", "已经有人在修了。" },
        { "Repair costs ${0} and you have ${1}.", "维修要 ${0}，你只有 ${1}。" },
        // 挂牌档名
        { "Old", "老房" },
        { "Basic", "标准" },
        { "Better", "优质" },

        // ── 装修 ──────────────────────────────────────────────────────────────
        { "RENOVATION - the cost is the nights you can't sell", "装修 — 代价是卖不出去的那些晚" },
        { "ECONOMY - cheap, and the room sits shut for a while", "经济方案 — 便宜，但房要关挺久" },
        { "STANDARD - pay extra to get it back on sale sooner", "标准方案 — 多花钱换早点上架" },
        { "LUXURY - straight to the top tier, straight out of your pocket", "豪华方案 — 直上顶档，直掏你腰包" },
        { "- room", "− 间" },
        { "+ room", "+ 间" },
        { "{0} room(s)", "{0} 间" },
        { "${0} total (${1}/room), {2} materials, shut {3} days",
          "共 ${0}（单间 ${1}），耗材 {2} 份，关房 {3} 天" },
        { "BUY 10 MATERIALS", "买 10 份材料" },
        { "START THE WORK", "开工" },
        { "Materials delivered.", "材料到货了。" },
        { "Can't afford materials right now.", "现在买不起材料。" },
        { "{0} room(s) shut for {1} days. Better be worth it.", "{0} 间房关闭 {1} 天。最好值这个价。" },
        { "Under renovation now: {0} room(s)", "正在装修：{0} 间" },
        // 破败房复原
        { "DERELICT ROOMS - {0} left to open", "破败客房 —— 还有 {0} 间没开出来" },
        { "PATCH UP - a handyman revives the old furniture. Cheap, slow, still shabby",
          "修旧家具 —— 请维修工把老家具救活。最省钱、最慢、依旧寒酸" },
        { "REFIT - new bed and bathroom. Sellable as Basic",
          "换必备 —— 新床加新卫浴，可以诚实挂 Basic" },
        { "FULL FIT - everything new. Costs a fortune, opens fastest",
          "换全套 —— 全部换新。最贵，但开得最快" },
        { "${0} total, {1} materials, {2} days shut", "共 ${0}，耗材 {1} 份，关房 {2} 天" },
        { "START BUILDING WORK", "开工施工" },
        { "{0} derelict room(s) under construction.", "{0} 间破败房已开工。" },
        { "No derelict rooms available to work on.", "没有可以开工的破败房。" },
        { "Derelict rooms need building work - see the RENOVATE tab.",
          "破败房要施工才能开出来 —— 去「装修」页。" },
        { "  reclaiming {0} derelict room(s) - building work in progress",
          "  正在复原 {0} 间破败房 —— 施工中" },
        { "None of those rooms can take this plan right now.", "那些房现在都接不了这个方案。" },
        { "Pick some rooms first.", "先选几间房。" },
        { "That one's already open.", "那间已经开了。" },
        { "The day is done. Settle up first.", "今天已经打烊，先结算。" },
        { "No such room.", "没有这间房。" },
        { "No such furniture.", "没有这件家具。" },

        // ── 家具名 ────────────────────────────────────────────────────────────
        { "Sagging Bed", "塌腰床" },
        { "Proper Bed", "正经床" },
        { "Memory Foam Bed", "记忆棉床" },
        { "Basic Bathroom", "基础卫浴" },
        { "Renovated Bathroom", "翻新卫浴" },
        { "Boxy TV", "老式方电视" },
        { "Big Flat TV", "大平板电视" },
        { "Sofa", "沙发" },
        { "Work Desk", "书桌" },
        { "Rug", "地毯" },
        { "Wall Art", "墙上挂画" },

        // ── 家具故障文案（无厘头浓度靠这些撑，翻译要保住那股一本正经的荒诞）──────
        { "THE BED HAS OPINIONS. It voiced one at 3am.", "这张床有主见。凌晨三点它表达了一条。" },
        { "BED FRAME SNAPPED. The guest describes it as 'a controlled descent'.",
          "床架断了。客人称之为「一次可控的下降」。" },
        { "ONE BED LEG IS SHORTER NOW. Nobody knows which one.", "有一条床腿变短了。没人知道是哪条。" },
        { "MATTRESS HAS DEVELOPED A CRATER.", "床垫塌出了一个坑。" },
        { "THE FOAM REMEMBERS THE LAST GUEST. Vividly.", "这团记忆棉记得上一位客人。记得很清楚。" },
        { "BED REFUSES TO RETURN TO SHAPE. It has given up.", "床不肯恢复原形了。它放弃了。" },
        { "SHOWER RUNS LAVA OR ICE, NOTHING BETWEEN.", "淋浴只有岩浆和冰，中间没有。" },
        { "THE TAP WHISTLES. It knows one song.", "水龙头会吹口哨。只会一首。" },
        { "RAIN SHOWER NOW ONLY DRIZZLES SIDEWAYS.", "雨淋花洒现在只往旁边毛毛雨。" },
        { "THE HEATED FLOOR PICKED A FAVOURITE TILE.", "地暖挑中了一块最爱的砖。" },
        { "TV ONLY GETS ONE CHANNEL. It's a shopping channel.", "电视只有一个台。购物台。" },
        { "THE TV TURNS ITSELF ON AT DAWN. Cheerfully.", "电视天亮自己开机。开得很欢快。" },
        { "SCREEN HAS A DEAD PIXEL SHAPED LIKE A MAN.", "屏幕有个坏点，形状像个人。" },
        { "REMOTE WORKS FOR THE ROOM NEXT DOOR INSTEAD.", "遥控器控的是隔壁房。" },
        { "SOFA ATE A GUEST'S PHONE. It is not giving it back.", "沙发吃了客人的手机。它不打算还。" },
        { "ONE CUSHION IS NOW STRUCTURAL. Do not remove it.", "有一块坐垫现在是承重结构。别拿走。" },
        { "DESK DRAWER WON'T OPEN. Something inside rattles.", "书桌抽屉打不开。里面有东西在响。" },
        { "THE DESK WOBBLES IN ONE DIRECTION ONLY.", "书桌只朝一个方向晃。" },
        { "THE RUG HAS A SMELL WITH A PERSONALITY.", "地毯的味道颇有个性。" },
        { "RUG EDGE HAS BECOME A TRIP HAZARD WITH AMBITION.", "地毯边缘已成为一处有野心的绊脚点。" },
        { "THE PAINTING'S EYES FOLLOW YOU.", "画里的眼睛跟着你走。" },
        { "THE FRAME WON'T HANG STRAIGHT. It has chosen an angle.", "画框挂不正。它自己选了个角度。" },
    };
}
