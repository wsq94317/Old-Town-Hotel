# Changelog

All notable changes to **Old Town Hotel** are documented here, newest first.

---

## 2026-12-15 — 120 · 读档先恢复镜头，楼上也能看到贵宾

- 修复独立程序在离线结算后首次自动保存时覆盖原镜头的问题。房间、楼层、旋转方向在此之前恢复一次，避免进入酒店后又被拉回，兼容旧版视角记录。
- 全景收起接待卡后，若队首是可以亲自接待的贵宾，前台入口会变为「前台·贵宾」。接待卡提前标明双倍评价权重与小费。两处跟随真实队首，中文和英文都可用。
- 存档、备份恢复和偏好设置写入时，如旧文件被短暂占用，会再次尝试原子替换。仍被占用时保留上次成功保存的文件和现有失败提示。

## 2026-12-15 — 119 · 钥匙选对了，客人还需要什么

- 提前接待贵宾时标明双倍评价权重。选房符合偏好与对房间的整体评价分开说明。客人仍有需求时，回执直接显示预计满意度和扣佣后最多能挽回的房费，可以进入住客留言。
- 从交钥匙回执打开留言时保持暂停。送出服务或决定先接下一位都可以直接回前台。小费、房费、耗用的回访名额分开结算。

## 2026-12-15 — 118 · 进店可以暂停规划，看房可以先俯视

- 设置新增进店时钟和看房视角。默认正常营业、斜视。选择暂停后，在开场或读档进店时先让玩家发钥匙、看房、排班，按继续才走钟。打开当班菜单不会改变原先的倍率。晨报和搬迁仍沿用各自的交接规则。
- 看房视角决定首次点开房间时的构图。可按俯视、斜视、整层的顺序切换，手动旋转不会被下一次切换抹去。全屏逐间查看保留玩家刚选的角度。设置使用设备配置文件，中文和英文共用。

## 2026-12-15 — 117 · 回来时仍能看全房间和楼层

- 保存经营视角的构图、房号和转向。读档时按当前可见区域重新取景，保留整层地图的返回入口，暂停营业时也能转向。手动拖动后的自由镜头独立保存。
- 旧档按酒店宽度识别正中俯视的平面图，修复十间小旅店的全景距离小于旧阈值导致操作按钮出错的问题。客人视角读档回到对应整间房，临时活动预览仍保留预览前的位置。

## 2026-12-15 — 116 · 两件故障可以分开选修或换

- 同房的床和卫浴都出故障时，晨报按件列出维修与抵扣后换新的价格。可比较两件都修、只换床、只换卫浴、两件全换的合价和最早可以打扫的日子。已送修的不再收费，报废件只提供换新。
- 下单重新核对整张报价。两件一起校验、一次付款，需修理的同时开工，换齐了才解除停卖。保修、复查和单件原有入口不变。

## 2026-12-15 — 115 · 换同款可抵上次修理费

- 床和卫浴各保存最近一笔真实付费维修。再次故障选择同款换新，原价扣除残值和上次维修款。收据不累加，不兑现金，免费修和旧存档不会凭空生效。
- 在晨报与房内方案展示修理和换新的差额。不同处理方式在前四周和七周有不同回报。

## 2026-12-15 — 114 · 在前台找到那张客人的好评

- 放置带房号和绶带的留言架。点它或收支页可核对展示日期、当前哪间空房合适、累计直订实收，错过晨报也能在 21 点前补贴。已结算的好评与来客在读档后保留。
- 开门时收起旧托管抽屉。全部住客满意时，在留言下看总体表现。

## 2026-12-15 — 113 · 让好评与投诉同时被看见

- 经营回顾新增好评卡，按真实服务原因给出住客对白、满意度和房费。按下好评上墙只改变预约意向。来店成功，回顾和逐房账单都能追到这笔免佣收入。
- 中英文界面与旧档回归，同一开局同样时间交接，201 的留言让朋友住进 204，营业利润增加 $80。

## 2026-12-15 — 112 · 让真心好评带来一位新客

- 识别实际付费超过锁价且满意度至少 103% 的客房留言。每三晚一张，原定客人优先，已有回访房不占用。直订按实际房型结算，读档不重复。

## 2026-12-15 — 111 · 在收支表看散客选房与收益

- 前台跨档匹配已知预订，散客按当天客群、可用钥匙、推荐房和真实账单规则估算，收支表单列调整。把回访、在住和昨晚账单链接放到收支摘要下方。
- 同样的 15,680 个营业日，首日误差 $4.58，16 点 $10.97，20 点 $10.39。预测不改变抽取客人和结算结果。

## 2026-12-15 — 110 · 交一把钥匙，到底多赚了多少

- 同一笔已知订单，对比原先的自动分房和实际亲自接待。先列房费减平台费，再列相对前台的房费变化、小费和预计差额。保留全店锁价、在住转盈与减弱动态效果设置，不计未来几晚、不重发奖励。

## 2026-12-15 — 109 · 让到店预报算出贵宾会怎么评价

- 已知的客人、可交付的真实客房一起估，按前台速度、品质、评价、费用试算首晚。下一个客人可看可能入住的房间、客群标准与预计实收，提示提前办理只能选当前已准备好的房间。收支按锁价、满意度变化与调整后佣金分列，排班仍按合同对比。
- 预估与实际入住共用订单算法，场景内的预估共用整备队列。复测 V108 第四天原先高估 $14 的情况。

## 2026-12-15 — 108 · 处理服务事件后，住客也会在房费和星级上回应

- 休闲厅、卫生巡查和设施事件听取最近入住的至多三间房，客房事件仅涉及事发房。一次处理只作用于当晚。预览两种处理的即时收支、扣佣后房费和合计变化。打烊以实际房间账单结算，回顾与回访分列。旧账单保持原样，宣传与加薪沿用独立规则。
- 比较巡查、争吵、收费后回访，在同一档跨语言重演两种决策，核实打烊和次晨。

## 2026-12-15 — 107 · 第十二张票，街坊送来金花章

- 试算时预告何时能解锁常客，跨过累计十二张票和两处场地后，两个会场都挂金花章，回顾保留获赠日期。无论票价，之后的每场都有一位常客优先按现价买票，包含在本地人数、座位上限和营业收入里，单列金色席位。
- 修复冷门场次的贵宾票先加常客再扣购买意愿导致奖励消失。旧档没有任何虚构的历史购票，滚动售票中途达标也要等到下次才生效。

## 2026-12-15 — 106 · 小厅给琴师留座，行李跟着客人到店

- 旅店、二店和庭院改用小厅的散步位置，给琴身、琴凳和茶桌增加寻路避让。排队行李使用共用网格的皮箱和铜锁行李，按等待人数收放，最多八件，切层隐藏。
- 前台火漆信移至牌匾左侧。加入小型酒店的场地、行李和经理路线回归。

## 2026-12-15 — 105 · 今天照常售票，明天再请读者来

- 博主来信同时给出今天正常接待和使用推荐的最佳净额。当天可以把推荐留给明天，照常开场，场次开始时才确认。只对读者有效期内的当日场次预选当前净额较高的组合，允许自选票价与场地。隔天没有再次延期按钮。
- 修正演出中离开游戏后重新生成舞台和观众的问题，英文售票页修正单人数量词。经营试算见 Docs/Inn-1215/Balance/Readers.md。

## 2026-12-15 — 104 · 把旅行博主的推荐变成真实票房

- 在前台点火漆信或查看，决定免单或照常接待。付费宣传立即从现金扣 $50，明天打烊前的下一场活动最多有三名读者买票。保留本来会到场的街坊和住客推荐，读者只买剩下的票。已开场的活动不改票数。
- 售票页和次晨利润明细都列出读者票款与已付招待费。没有重复扣费，也没有虚构酒店住客。跨日和读档沿用原始有效期。

## 2026-12-15 — 103 · 在经营视角读现场来信、决定和查回执

- 服务事件可以从顶部打开，经理仍可走到现场处理。两种方案都先看金额、威望、士气与截止时间，等做出选择才有实际收支。加薪时预览的对象和生效对象相同。可先退出，未超时可以继续。
- 现场改成有封蜡的信，暂停时位置固定。补全 13 类事件和检查通过与未通过的中文文本，档案上用原文匹配，英文保留。

## 2026-12-15 — 102 · 事件只在开放的楼层和当班时间出现

- 餐厅要在有餐厅的地图才会接到事件，晚间故障同样遵循实际楼层。每日事件按真实的开始时间起计两小时，最晚打烊结束。快速托管回来不向新入住的客人追收下午的罚单。
- 保存当日事件、原始时限和今日已出现的事件种类。同一日重进游戏不会刷新已领取的事件。旧存档缺少处理记录时略过过去的场次。

## 2026-12-15 — 101 · 托管过后，已经入住的旅客不重排队

- 在托管和读档后，按入住日、房号和订单重新定位每位在住旅客。跳过已完成的放行李与外出，只继续演接下来的行程。保留正常入住、外出和离店时的前台动线。
- 同时清理已离店演员的排队和退场回调，避免下一位客人接手上一次的行程。未改变经营随机数、账单和客房可售状态。

## 2026-12-15 — 100 · 从住客的回复看到服务改善

- 前台亲自接待的客人将沿用自己的造型，留言和回复显示同一位客人。林女士用专属形象。选择关怀后，看满意度、扣佣前后和分量，晨报再用结账时的实际条件核算一次。
- 保留过去已经确认的回复。旧版账单未记录服务前满意度，只展示已有依据。调整晚市计入营业额的提示，避免提早显示已结算。

## 2026-12-15 — 99 · 晚间留一小时读住客留言

- 酒店的托管页可以照常直接打烊，也可以让经理先经营到 21:00 并暂停，过了这个时间就原地暂停。前台、晚餐、清废及客流沿用实际托管规则。回访后可去现场，或直接交给经理打烊。没有合适的留言也可以继续。
- 同一分钟交还经理会把前后两段合并在同一份交接报告里。重新校验当天日期、托管页面和结算状态，连点打烊不会多过一天。

## 2026-12-15 — 98 · 知道哪间房值得多留意

- 晨报回顾用实际账单找出加权后最不满意的一间，全部达标才挑好评。房间品质不足时对照该类住客的真实期望。区分入住人数、结算间夜、评价权重和滚动星级，不把累计满意度直接写成扣掉的星星数。
- 展开明细能定位该房的逐房账单，核对实收、佣金和改进建议，返回时保留展开状态。新账页保留打烊评分，下一晚可以对照。没有前晚记录就只显示当前评分。评分、分配和扣款规则不变。

## 2026-12-15 — 97 · 把经理交接、次晨收付款和手头余额对上

- 七晚营业利润不变，另记每次晨报的实收、实发和实际还贷，含从保险箱直接代扣的部分。付款后保留金额。利润走势页可按日期回看。旧档缺少的记录保留空白。
- 托管注明期间、经理接待、全天回款、托管期间已付和交接时债务，另列交接之后的晨间动作和当前账户。明确委托到打烊和离线过夜如何发薪。

## 2026-12-15 — 96 · 亲手把一间房交给下一位客人

- 亲自整备时逐项换好床单、收起浴巾和清除拖鞋脚印，完成一项让出对应视野。做完三处才消耗每日次数。退出则恢复原状，普通房与自定义房都支持，验房只作检查。
- 完工后对照员工原预计时间。如果有设计委托，可以当场领取、看房间布置总账，也能先去接客，再从房卡、设计委托或晨报领。

## 2026-12-15 — 95 · 花园房回本了吗

- 房卡领取委托金后保留到账金额及本房布置净额，重新进设计委托页仍能查到布置累计费用、已收奖励和差额。旧档缺少布置费时显示能核实的奖励。新增提示与晨报收款支持中英。
- 仅成功应用计支出，按家具回收抵扣后的实付累计。图纸、试装不转移账目，委托验收后尚未领取也不入账。保留房费独立结算。未调整委托金额。

## 2026-12-15 — 94 · 读档时保留当班位置、接单路线和剩余休息

- 在同一天、同一规模酒店读档，核对员工、岗位、班次与地面后恢复。前台真正站在柜台才算接待能力。回岗、巡房、补给、休息和在途工单按当前地图重新寻路。旧单在发出前重新检查房态与认领情况。
- 清洁和验房同时保留工时、进度偏慢提示和未结束的休息或偷懒计时。旧存档没有记录的岗位沿用入场逻辑。
- 全班在岗时中英文交叉读档，三人位置、清洁进度和预计交房窗口一致。

## 2026-12-15 — 93 · 清洁和验房可以接着做

- 每间房分别记住当前清洁或验房做到几成，换班或中断时接手人只做剩余的工作。读档时仍在同一班、负责这间房的员工从现场继续。无人负责的工单在队列里保留进度，交房预报同步扣去已完成工时。
- 房间交给下一位客人、换阶段或封房会清掉旧进度。安装新布置会在付款前提醒需要重新打扫，停止原验房单。旧文件里没有进度的房间仍从零开始。
- 清洁和验房分别用中英文交叉读档，未重复派工。810 项模拟、39 项场景回归和 7 项接续场景测试通过。

## 2026-12-15 — 92 · 预览和装好后的房间从同一扇门看进去

- 根据每间客房的真实门向摆放窗、家具、画作与选框。反向房间也能直接拖到所指位置，旋转的方向一致。旧存档无需搬动家具。
- 旧床头柜拆掉时一起关闭床头灯。房内有新落地灯时将光源移到灯罩下，窗光跟随窗位。反向房的工作室同步调整打光，减少反光。减少动态效果也会取消选框呼吸与物件缩放。
- 810 项模拟和 24 项场景回归通过，含两侧房间实际拖拽、端厅、三楼、灯具移除。

## 2026-12-15 — 91 · 客房打扫时可以保留试装再回来

- 设计页会暂停营业。打扫中可以一键保留试装并返回客房，提示此前暂停的玩家恢复时间。关闭其他可用预览时，也可以继续编辑或保留或放弃。
- 各房间试装随酒店存档，不占四个手动方案位。恢复时复核房间版本和家具归属，应用时才扣款。支持撤销到实际布置，切换主题不会叠加两套未付款的摆件。
- 补齐英文布局错误和服务状态提示。主题卡把设计分移到标题旁，留下完整的客群与小费。810 项模拟和 14 项场景回归通过。

## 2026-12-15 — 90 · 服务事件可以先看现场，再决定是否亲自前往

- 经营视角的「查看」只移动镜头。事件标明楼层，保留走动模式入口，在走动模式按「前往」会自动找路、乘电梯、到现场。
- 经理停在电梯内的旧档仍能在其他楼层给客房下单。只有在亲自走动且需要选楼层时才会显示电梯选项。
- 从实际出现问题的第三天旧档完成 208 清废、三连盈、第四天扩建及 301 看房。中英文界面和 30 项场景回归通过。

## 2026-12-15 — 89 · 第一家旅店的扩建进度

- 酒店目标页列出开业四项成绩、三日连盈和两条房间路线，按实际结算记录显示已经完成的房间、剩余天数和间数。通往房态图时可以直接指定下一间。
- 已经连盈三天保留成绩，遇到故障按当晚房间状态验收。新存档和老存档都不需要添加保存字段。

## 2026-12-15 — 88 · 让首单回执对上今晚利润

- 三单回执显示在住客人覆盖的收支和待接订单贡献，合计对上顶栏和收支页。同步背后的现金，首日相邻的两位旅行客使用不同肖像。
- 金币只在小费旁的空白处显示。减少动态效果同时关闭文字缩放。用实际渲染边缘检查文字和金币的间距。

## 2026-12-15 — 87 · 签约前先算七天

- 试算整张班表增加的七天工资、一次性签约费和对应的旧房晚数，包含周末、夜班和被调回来的同事。改变班表和房价会影响试算，查看不扣款。
- 候选人一直轮休、预留工资不足、现金付不起签约费时单列说明。中文版、英文版和竖屏按钮回归。

## 2026-12-15 — 86 · 扩到老街洋楼，街坊每天推荐保洁

- 老街洋楼起，每日原名单没有保洁时补一名保洁。签约费、排班和工资沿用正式规则，巷口旅店与经典酒店沿用原名单。
- 扩建页、候选人和合同提示。保留旧候选顺序及读档标记，测试双补位和第 5 位签约。

## 2026-12-15 — 85 · 比较免费整备和付费加急

- 选中房间时按相同的订单、员工和时钟估算，列出保洁截止 16 点能交回的房数，以及整店今晚能接几单。加急付款前能同时查看现场预计收入和托管时两种方案的差额。
- 预览考虑已有清废进度、班表优先顺序和工坊排期。夜班房费分开列至次日，未派工不预扣费用。

## 2026-12-15 — 84 · 交房的钥匙与减少动态效果

- 客房复原显示带酒店徽记的黄铜钥匙，实际进账保留金币。合并重复提示，交代复原房号或数量，以及接下来能否安排入住。
- 整店的奖励特效不会盖住排班、账本、菜单或全屏看房。减少动态效果也会停用飞币、钥匙特效、镜头震动和旧版结算的金币雨。

## 2026-12-15 — 83 · 排班前对比保洁的两个选择

- 有清废任务时，排班页同时预览先整理退房、先清废各能搬完几间，其中几间能赶在 16 点前清洁验收，今晚全店能再接几单。
- 招聘及试排班表也可查看清废房真正可入住的增量。委派保洁收工后，收起当日试算。

## 2026-12-15 — 82 · 托管时的清废与退房安排

- 排班和招聘时，按打扫、验房、房间清废、原住客交还钥匙的实际顺序试算。清废占用人手，搬完的房间还要整备，16 点后的任务不计入今日委派产能。
- 保留现有的排班和收益规则。试排不会推进时间、调动员工、创建家具或改变后续随机结果。

## 2026-12-15 — 81 · 加急订单的当晚差额和免费选项

- 同时列出扣佣后预计新增回款，和减去本次工程及补货支出的差额。明确单房回款可能来自其他房间的转单。按相同的挂牌情景估计回款，单独列出今晚预计多接几位。
- 单间确认页可直接改派保洁免费清废，整批可保留选择后核对免费派工。改派时旧付款按钮失效。

## 2026-12-15 — 80 · 把退房后的整备排入接待预报

- 只给已排定的离店客房估算退房、清洁和验房时间。在保洁、验房到岗且预计来得及时，把房间算进后续的接待能力。当前可售房数与账单不变。
- 在到店预报中可点房号去办退房，工坊确认页也会考虑这批客房。正常续住、未安排退房和无人整备的房间继续排除。

## 2026-12-15 — 79 · 报价会告诉你加急能否多接客

- 把工坊的报价、排队、整批交付和现场倒计时接进单间、批量、到店预报和客房视图。确认前对比预计接待单数和扣佣后的差额，若没有新增订单，会提醒免费清废。
- 交付跨过打烊，旧确认按钮立即失效，查看新报价再决定。修复同一时刻交付多个房间仍提示只复原一间的问题。

## 2026-12-15 — 78 · 巷口旅店的加急修旧与当晚接单试算

- 新下单的街坊工坊修旧按每间 90 个营业分钟排队，整单交付，包含清洁和验收。若交付时已打烊则次日开门交钥匙。$150 和一份材料的单价、批量折扣不变。大店和旧订单保留原进度。
- 交付前不会假增可住房间。按到店时刻、前台完成时间和真实工单估计今晚能多接几单，交付后按实际成交计房费。支持读档续工、队列、跨日与托管。

## 2026-12-15 — 77 · 让重新营业的房间接到第一单

- 巷口旅店四间闲房的旧床和卫浴按同店家具状况生成，已有家具保持原状。交付验收后，经济客订老房时，若匹配度与最佳老房相差不超过 1 个百分点，前台优先安排尚未收到首晚房费的复原房。原有房价、邀请、推荐房和亲自交钥匙的选择保留。
- 房态、房内信息和客房回款页标出首单优先。暂停时托管交付的床、卫浴仍会显示，房牌与飘字反馈按实际时间结束。标题改为当前店名与房间总数，缩短时段提示，保证暂停状态可见。

## 2026-12-15 — 76 · 开门时的待退房旅客

- 将接手前的住客标为待退房，和今晚可结账的住客分开显示。房态、楼层、房门和全屏看房的房号都沿用这一区别。
- 点房号可提前为这类住客退房，暂停时也能立即委派清洁。若先去接待，客人照常自行离店。不会重复收费，也不能提前退掉正在计费的订单。

## 2026-12-15 — 75 · 前台收银机与小店纪念

- 在真实柜台上点收银机，首日预览当晚收支，结过账后直接翻最近七晚的营业账。收银机小窗显示上晚净利，领过第一笔营业款后出纸，连续三晚盈利镶三枚菱章，首次还清贷款挂上金钥匙。扩店保留。
- 调整前台铭牌的高度和反光。钥匙架根据现有楼层和房号排布，十间、二十间阶段不再挂着并不存在的 211 和 212。

## 2026-12-15 — 74 · 在日结和收支页翻看最近七晚

- 营业利润柱状图可点选日期，分开显示当日净利和上一晚变化、客房扣佣后收入、工资、其他实扣、小费、客流。可跳到历史最佳，最近一晚仍能核对逐房账单。
- 跨天、选日、返回账本和结算路径的 8 项场景测试通过。完整首周、英语重读与额外高薪造成的亏损场景详见 Docs/Inn-1215/Playtest.md。

## 2026-12-15 — 73 · 保留过去七晚与最高盈利的账页

- 打烊按真实房费、佣金、其他收入、工资、利息、净利、递钥匙小费和客流记一笔。夜班接到而尚未结账的房间不提前计费。后续取款、还贷等现金流动不重写旧账。
- 七晚滚动，最高盈利保留首次日期和酒店。首次还清贷款另记日期。扩店、备份和读档复制独立记录，旧档下一次打烊开始记录。
- .NET 776、Unity 编辑器 1,137 项通过，覆盖实单、平纪录、亏损、旧存档、九天后搬店和再次破纪录。

## 2026-12-15 — 72 · 在晨报比较还款，确认后才支付

- 晨报收付款可切换随规模或小额方式，金额不变时把按钮收进规则。贷款页也能调整。托管使用同一选择。付款回执区分已还款、本期利息与债务净变化。
- 预留工资后仍有足够资金，一次核对超过 $2,000 的余额，确认后提早还清。额外偿还仍需确认。测试见 Docs/Inn-1215/Playtest.md。

## 2026-12-15 — 71 · 让还款跟上大店的收入

- 小旅店和经典档保留原额度。洋楼起，先留出工资，超过 $150 的还款还要留够 $6,000 周转。大店上限随规模增长。可选择保留原上限。
- 晨报沿用打烊店面的还款条件，搬店不会改变已列账单，旧晨报原样过渡。对照见 Docs/Inn-1215/Balance/Installments.md。
- 772 项 .NET 与 1,133 项 Unity 编辑器测试通过。

## 2026-12-15 — 70 · 团单从报价到推荐

- 洋楼起在房价页和未来七晚查看团队直订，核对房源、人手和挂牌要求，接单前确认锁价。账单、递钥匙和晨报标出团客。
- 团单分别列出已结房费、在住预估、缺席和待接。可直接定位团内最低账单和最能挽回房费的回访。推荐后按同一晚普通团价显示锁价增量。
- .NET 765、Unity 编辑器 1,126、场景筛选 59 项全部通过。两次实际接待结算见 Docs/Inn-1215/Playtest.md。

## 2026-12-15 — 69 · 老街团体直订与熟客推荐

- 从老街洋楼起，按明日客房、已售订单、散客及排班试算可接人数。一次接一团，按真实订单锁价、办理入住、评价和结账。
- 全团结清并达到锁价的 95% 后，下一团提高五个百分点报价。已签团单跟随扩店保留，夜班部分待次日账单。第一家旅店和经典模式不加任务。

## 2026-12-15 — 68 · 招聘前看接单变化，夜班按真实结账日对账

- 招聘、排班、解雇确认都显示同一批订单的托管试算。空房多但无人预订时，能省下来的时间与实收房费分别说明。
- 候选人本会轮休时，可在签约页比较全员班，确认后才同时签约并调整该岗位日班。夜班保留，返回不改班表。
- 区分今天工资与夜间接单的下一次结算。晨报的利润明细与服务页均能查看，存档读回后仍能对应到逐房账单。

## 2026-12-15 — 67 · 同一批订单试排班表

- 试排增员、减员或夜班前，分别预估现有清洁积压、可接订单、含夜班的工资与房费扣佣金差额。独立名单保留疲劳和岗位，试算不改变今日接待。
- 8 项边界测试。固定决策的 9,216 个托管模拟日里，加入离岗与疲劳后的预测有 8,926 天人数与日结一致。

## 2026-12-15 — 66 · 让经理看见每一晚离下一栋酒店还有多远

- 在接管欢迎页、目标、章节表、晨报和投资页呈现扩店条件。主线分清已结房费与在住预估。金色进度为真实账单，浅绿色提示当前住客的预计贡献，新增楼层或两翼的收入单列。
- 领完扩容后，根据前台队列、住客要求与当晚散客提供分房、回访、橱窗推荐操作。可直接查看逐房费用。目标达成后出现扩建入口，扩店不丢待收款和待付工资。
- Unity PlayMode 回归 57 项通过。以首间旅店验收完成的测试存档接管洋楼，按实际经营完成 7 次结算，切换中英文、重新加载、接管花园酒店。共 42 个房晚扣佣后 $2,779，新开三楼贡献 $885。

## 2026-12-15 — 65 · 分开领取扩容与接管新店，给中间两栋楼留出经营时间

- 接管老街洋楼后，本店累计扣佣房费 $2,400。花园酒店为 $8,000。房间验收达标就能先领保险箱，扣佣房费达标后可接管下一栋。两项顺序自由。已接管的旧档维持原条件，巷口旅店首轮不加要求。
- 每晚从真实逐房账单记一次，保留全店房晚、新区域贡献和最近一晚进度。扩建预览和重读存档不增加数字。96 个起点中，快速清废并增聘员工进入大酒店的中位日期由第 10 天变为第 19 天，基础换新路线仍是第 27 天。
- 744 项 .NET、1,105 项 Unity EditMode 通过。本单元是经营规则，下一单元接入双语界面与场景试玩。

## 2026-12-15 — 64 · 留出工资再还贷，首日能拿去经营的钱看得清

- 新旅店按晨报中扣完工资、利息的净利润计算 35% 建议还款，最高 $150，先留出未付工资。取款、先发薪、托管接手都使用同一笔账，主动额外还款仍可在财务页操作。经典酒店沿用原来的两种算法。
- 阻止旧操作入口一次扣两次现金，处理账单时核对最新金额和已付款状态。手动还款后重新加载或将当日交给托管，不会再次支付同一期。
- 128 个起点对照，基础换新路线第 14 天可经营客房平均从 12.9 增至 15.9，第 40 天平均多欠本金 $805。中文首日实测净利 $142，建议还款 $50，收齐款项并发薪后现金 $2,551。739 项 .NET、123 项 Unity EditMode 和 56 项 PlayMode 通过。

## 2026-12-15 — 63 · 回访后，能走近看看送到床边的心意

- 茶壶与点心、折好的寝具、成卷浴巾、带小灯的工作台均按实际送出项目放进客房。按床的朝向构图，标出房号和挽回的净房费，留在房间里供仔细查看。看全房、拖动、换房和跨天均可退出。
- 读档按当晚记录恢复一份。收走后恢复客人原有行李陈设，跨天只收起尚在使用的配送特写。陈设不占家具栏、不挡路、不参与二次结算。
- Unity 回归 52 项通过。另用同一晚的隔离存档分别查看四种模型，核对金额、读档、跨天物品与镜头。

## 2026-12-15 — 62 · 读留言，回访一间客房

- 从收支、在住账单、房间或晚间提醒进入回访名单。先按可挽回的净额比较，再听客人讲需求，选择热茶、寝具、工作台或浴巾。确认前可改选或查看其他房间。
- 服务贴合需求会得到不同的回复。客人收到物品后可查看扣佣前后的实际变化，回到对应房间，或核对已计入预计日利润的收益。
- 当晚的报价说明和次晨的房费明细都记录本次回访。送出后可存档并切换语言继续，不会重复服务。

## 2026-12-15 — 61 · 住客回访与房费挽回规则

- 每个营业日可为一间房提供一次关怀，同一次住宿最多回访一次。按客人实际少付的房费、房间情况、等候与需求生成选项，优先列出可挽回净额较高的房间。
- 客人对服务的反应体现在原本的满意度和账单里，回访不改订价、不清除瑕疵或退款原因。回访预估、结算、佣金、口碑、存档和续住使用同一份记录。
- 本次验证模拟和读档规则。回访界面与客房内反馈随后接入。

## 2026-12-15 — 60 · 四十间酒店的餐厅与健身房

- 扩建后两层公共楼面新增宴会厅、窗边座、咖啡吧、茶座、伸展区、平衡球、单车区和更衣区。保留中央厨房与器械。大件家具与通道在场景烘焙前一起定位。
- 设施访客会从电梯走到新区域。整层地图可以直接点地标，支持旋转和中英文切换，未解锁的健身房仍不开放。
- 修正小旅店晚市收入提示的位置，移动到一楼茶座。设施地点名、提示及进入后的标题随语言设置。

## 2026-12-15 — 59 · 在入口挂牌，修正扩建后的地图

- 在大堂入口旁立起双面木牌，显示当日房号、锁价、备房和售出状态。指挥模式下靠近点牌可查看推荐，步行模式仍可点地走动，行人会绕开木牌。
- 调整入口镜头和盆栽位置，避免挡住价格。四十间规模的大厅标记随扩建移到实际电梯，新添阅览室和餐厅定位。楼层栏能识别茶座与钢琴厅。
- 检查十间、二十间、四十间、百间以及旧档的入口路径。中英文木牌共用报价与动态字库。

## 2026-12-15 — 58 · 从房价页向散客推荐一间房

- 房价新增推荐房页，显示下一组散客、备房状态、原价与推荐价，可以预览、挂牌、换房和撤回。工程回款记录、单房调价、今晚预估、晨报和逐房账单都能找到这笔交易。
- 有明确推荐且仍有散客时，只要还能按已订档位交房，前台便会避免把推荐房免费升给低档订单。没有同档房时照常服务预订客，成交页和晨报会说明实际订单的去向。
- 增加从第一天复原 207 房到次日挂牌、撤回、读档、记账的操作回归。中英文共用房态、渠道和房晚数据。

## 2026-12-15 — 57 · 今日推荐房的客流、报价与结算规则

- 以真实散客队列为准。每天至多成交一间，前台入住前重查挂牌、品质、可售状态和现有预订。可提前为当天待清扫的房间挂牌，不锁库存，也不增加客流。
- 老房只推荐工程交付后的首晚，维持原价。标准房九二折，优质房八五折。预订与夜班正常办理。直订客人免佣，房费仍按满意度结算。
- 存档保留当天挂牌与售出状态。晚间预测和房单保留对应的报价。此版先核对模拟，入口与场景反馈在下一版接入。

## 2026-12-15 — 56 · 房间试算拆分已售、单晚收益和工程支出

- 房间卡按实际出售一晚试算挂牌价、佣金和扣佣金额。空置收入为零。复原方案和确认页按交付后七晚均价试算，显示当前全店和同档已订间夜，避免拿当晚客流推算长期回收天数。
- 复原和停卖修复按新增销售计算，在营房翻新只计新单提价后的扣佣差额。切换是否提档时同步更新，保留挂牌的在营房不虚报价格回报。
- 批量订单分别核对每间房的状态和可提档品质，使用含补料和折扣的整批报价。参考金额未扣固定费，也不假设散客一定购买。

## 2026-12-15 — 55 · 小旅店的首周客源与前台服务

- 初始小店按普通、保守或清仓策略接单时，前七个入住日每天最多新增一笔贵宾预订。其他询价由单晚预算客或连住商务客承接，周末加价不影响此规则。散客、连住、已售订单和主动采用高价策略的订单沿用原规则。
- 十间店办理入住前十分钟不扣分，超过后按客群扣分。其他规模维持五分钟。明细保存每笔房费当时的标准，旧账单按当时的五分钟标准解释。
- 晨报服务明细和逐房账单增加中英解释。首晚超时可查看超出几分钟，以及下次怎样提前干预。

## 2026-12-15 — 54 · 托管时按时退房，读档时暂停营业

- 托管和离线结算按营业时间处理开局原住客。退房后正常进入清扫和验房，当天即可再售。已存在的连住订单由住宿账本结算，原住客不会产生第二份收入或小费。
- 保存一半的退房倒计时可继续。旧版托管留下的异常长倒计时会重新排入早间退房，手动退房后立刻交班也会正确交接。
- 酒店加载时先暂停，主菜单和晨报阅读期间房态计时停止。打开晨报后再开门，恢复玩家原先选择的速度。

## 2026-12-15 — 53 · 晨报里查看停卖房并安排维修

- 从晨报付款页直接查看因床或卫浴损坏而停卖的房间。显示房号、挂牌价、保修、可用的复检、维修工期及折旧换新费用。二次确认前不扣费。
- 同间房需要修两件必需品时合并报价。付款前复核报价和可用现金，整单处理，施工中的项目不会反复收费。旧家具的修补、临时固定及报废标记随存档保留。
- 中文和英文均可在晨报中办理，现金与保险柜分开显示。

## 2026-12-15 — 52 · 排队只影响第一次结账

- 等候折价只计入该次住宿的首笔房费。保留实际排队记录，连住的每一晚仍分别按房间品质、设施、住客标准与家具偏好计算。夜班开出的新房单从首次结账开始算。
- 对旧存档按同一房号的在住订单总晚数和剩余晚数恢复已结晚数。逐房账单改为显示续住第几晚。第一晚的账单仍能核对实际等待时间。
- 核对固定种子的模拟基准并更新跨引擎对账文件，首日完全一致。

## 2026-12-15 — 51 · 逐房账单解释房费增减

- 营业中打开酒店收支可以查看每间在住房的预估。打烊后从利润明细进入逐房账单，第二天仍可在收支页回看上晚记录。点选不同房号可以读对应建议，营业时可直接定位。
- 每间房分别列出锁价、实收、佣金、扣佣后房费及主要影响因素。排队、品质、设施、家具偏好、接待体验等使用正式结算数据。退款、小费与其他收支另计。
- 保存上个营业日的数据快照，支持中英切换。旧档没有明细时保留原有汇总。存档缺损或重复行不会补造记录。

## 2026-12-15 — 50 · 今晚利润随真实订单变化，接单回执显示转盈

- 账本、房态、顶栏共用今晚预估。拆开现有住客和未接待的机会，逐单计算锁价、满意度、平台抽成和晚市。临近打烊按实际在岗前台排除办不完的单，连住客每晚只计一次。
- 到店预报与收支读取同一份工单队列。只有预计能及时完成验房的房间才计入，依赖整备的订单数量单列。收支可直接接待下一位或查看到店安排。
- 交钥匙回执保留待结房费和已到手小费，新增本单预计贡献及在住预计利润变化。首次跨过当日成本时高亮转盈。
- 14 种策略、80 个种子、14 天的纯经营回测中，开门预测平均绝对误差由 $110.2 降至 $22.3。后续客人满意度、临时离岗和玩家操作仍可能改变结果。

## 2026-12-15 — 49 · 晚市只收一次，利润表可以对账

- 晚市统一在模拟时钟 20:00 按当时有真实房单的住客收取每间 $8。亲自值班、快进、读档与委托共用同一天的收款记录。夜场的盈亏也按天记账。
- 旧存档保留已有收支。缺少明细时列为其他收入，过点读档不会再发一笔钱。新档账本分列房费、晚市、活动、夜场和其他收入，单独标出从手头支付的夜场亏损。
- 修复解锁设施当帧未生效和茶座收入提示飘在地图外的问题。自动化增加读档、委托、空住客、现金不足和跨晚结算等回归。

## 2026-12-15 — 48 · 从交付到回款

- 晨报增加交付、首笔房费和抵回工程款的提示。酒店收支页与单间挂牌页均可查看分房回款、第一晚、最近一晚、工程实付及未抵金额。按最近一次工程起算，已售待结单独显示，佣金和已批退款只扣一次。
- 单间与批量工单合并校验资金和仓储，当单购买的缺料记入实际投入。按现金总额分摊余数，未记录付款的旧工单不猜测金额。修正晨报预估漏掉可追回的保险箱溢出款。
- .NET 669/669，Unity 相关 EditMode 67/67、PlayMode 27/27。两间首晚分别回款 $262 和 $62，现金收款不重复。

## 2026-12-15 — 47 · 小旅店工程与新客询价

- 为旅店成长线重算工期与成本。修旧复原 $150，换床卫浴 $560，全套换新 $1,680。批量折扣保留材料成本，避免拆卖套利。单间和整层均能选择保留挂牌或完工达标后上调，施工中支持逐间修改，读档和扩建保留委托。换新计入复原及翻新，旧档保留原定价与进度规则。
- 新单首选档位已满时，允许选择覆盖整段住宿的较低价位。原订单锁价。选房卡突出客人关心的距离、朝向或品质，修复英文扩建标题截断及部分施工单复数。
- .NET 664/664，Unity EditMode 相关 55/55，PlayMode 22/22。三晚正常经营达成首章，第四天迁入老街洋楼。

## 2026-12-15 — 46 · 三个槽位的切换与还原

- 经典酒店标题页直接提供开小旅店入口。设置内可查看三个酒店的规模、经营日、时间、余额，选择 10 间起步或经典模式。重新开局会先备份原存档，并有取消入口。
- 增加按槽位分页的本地备份历史，扩建和重开前的备份都可从游戏里选回。还原前保存一份即将被替换的文件，恢复时保留原文件内容，拒绝跨槽和不可读的备份。记住上次指定的酒店。
- 三个独立的 v10 测试档中，从第三槽重开、还原百房旧店再取回小店，启动时正确选择第三槽和英文界面。Unity PlayMode 18/18。

## 2026-12-15 — 45 · 按自己的节奏扩建

- 经营目标、晨报和本店投资页都能领取或使用扩建资格。扩建前可查看实际房号，领取后可暂缓。10 → 20 → 40 → 100 间依次交付 2、4、8 间可立即接客的房间，保留旧房间和经营进度。最后一章还有重开条件。
- 扩建先写入独立备份并读回检查，再写新规模。交接页显示新钥匙，提供查看第一间和返回前台两个入口。修复从 40 间店切到百房酒店后员工沿用上家电梯落点的问题。遇到无法解析的当前存档、版本过高或物理房号异常时暂停覆盖。
- .NET 654/654，Unity EditMode 1012/1012，Unity PlayMode 新旅店专项 5/5。连续扩建用测试档预置章节资格，实点领取、取消、确认和查看，逐级核对门口与房间寻路、在住账单及两个工单。

## 2026-12-15 — 44 · 十把钥匙的第一家店

- 新档进入两层巷口旅店。每层 30 × 16，二楼一条走廊连接 201 到 210。保留老档的七层百房布局。新建前台、茶座、演奏角、员工休息室、走廊灯具、老街店面与沿街树木，调整两场活动的坐席和机位。
- 地图、整层视图、房态表、选房、批量施工、房间清单、电梯、设施消费及经理行走按在营楼层生成。单层房态表显示实际挂牌或锁价、达标情况、清洁或工程状态，区分接手前已入住的旧客。
- Unity PlayMode 分组测试 50/50 通过，含新旅店实走最远房门、全房寻路、首单后切换语言、读档和百房回归。四个玩家存档文件校验未变化。

## 2026-12-15 — 43 · 小旅店的模拟规则与扩建存档

- v11 存档记录旅店规模，缺少标记的旧档保留百间经营规则。新路线分为 10、20、40、100 间，章节目标按规模设定，可经营客房与在营翻新房两条路线都能通过验收。
- 新旅店六间开业房的旧家具经过维护，仍需留意磨损。验收后可生成独立的扩建存档，分别增加 2、4、8 间带家具的开业房，其余房间待复原。预览不影响当前营业。
- 13 项模拟测试覆盖房号、双路线、旧档、连续扩建与物品编号。此版本先落模拟规则，场景入口在后续版本接入。

## 2026-12-15 — 42 · 语言切换后的楼层按钮与回访说明

- 重建楼层入口时同步刷新楼层名和区域名。补上营业中切换语言时入口可读的自动断言。
- 林女士的初住房和下次入住的房间分开标识，两条回访路线都说明由员工免费清废。中文菜单补充暂停提示。

## 2026-12-15 — 41 · 中英文设置与场景标识

- 标题页及营业中的菜单增加「设置 · Settings」。简体中文与 English 即时切换，更新前台、楼层标牌、设计桌、仓库和客房标签，切换期间保留未结房费、暂停状态和选中房间。
- 音乐、音效各有五档，镜头灵敏度有三档。减少动态效果可关闭镜头滑动过渡、按钮缩放和现金跳动。选项随设备保存，兼容旧版静音记录。存档、新开和重开操作归入独立页面。
- 补上三项 PlayMode 回归，覆盖实际按钮命中、营业中换语言、旧档静音、重载后的音源音量，以及隐藏楼层的标识。

## 2026-12-15 — 40 · 从前台找回标记

- 经营视角下，旋转后切俯视会保留相对于房门的转角，和全屏看房一致。加入 350 房实点转向、俯视、整层、回前台的连续断言。
- 经营房卡的废房状态统一为「待复原」。有标记时在「全屏看房」前保留星号，标记的增删仍在看房页操作。

## 2026-12-15 — 39 · 维修、换新与经营决策

- 故障房卡预告修理和换新费用。把单件故障逐件比较，按需打开整间翻新，维修或换新先核对再付款。给出修后健康度和基础日故障率。
- 允许按同款折旧换新，保留原布置和样式。未修复其他必备件时继续封房，恢复时进入清洁验房。付款前预告可运营与翻新在营变化。
- 读档盲测后，在房态表、平面图、楼层提示和房卡显示标记。修正中英文窄屏截字。
- 新增报价、变价、未处理故障、资金不足、位置保留、取消和重复点击测试。

## 2026-12-15 — 38 · 全屏看房

- 从房卡暂停进入全屏，按房态连续看房，保留相对门口的旋转角度。支持俯视、前后切换、跨楼层、回房卡和回前台。
- 可随存档标记一间房，从「楼层」切回或带路。未标记时保持原有菜单高度。
- 运行测试覆盖跨楼层、标记及取消、暂停与恢复。安全区用例把独立命名的手册入口和其余三个按钮一起检查。

## 2026-12-15 — 37 · 三步经营手册

- 手册按第一单、找房、账本、翻新分四页。每页三步，停留在同一屏内。补上第一单入口、旋转角度、可运营和可入住的区别、回款何时可花。
- 可暂停进入选房、平面图、全店房态或待复原筛选。清晨先看昨日账本。增加手册导航、时钟和现金保护测试。

## 2026-12-15 — 36 · 保住房间和发薪资金

- 复业方案先给房态、发薪缺口和可借额，首间免费保修优先。回款与工资、借还款、批量翻新、合约、长期目标按需展开。
- 按暂停时保修、抢修、临时修补立刻同步场景。整备时间改用区间，标明待结房费。困难局不再推荐先买设施。
- 工资不足、借款和提前还款先核对剩余资金。利息预览和打烊共用计算，拒绝过期确认。新增场景交互与取整测试。

## 2026-12-15 — 35 · 夜间故障与章节复验

- 验收记录两条路线的打烊前后计数。已过线但夜里故障落选的酒店，可以在开门前抢修一间、重新验收。消耗 2 份库存或首间保修。可取消，开门后失效。
- 昨日账本显示故障房号、消耗、结果和下一章。领取后能看见保险箱新上限和前台金钥匙，现金不变。
- 酒店旅程进度在存入和读出时都复制独立状态。测试包括材料不足、重复提交、房间损毁、读档和两条验收路线。

## 2026-12-15 — 34 · 经营事件和可核对的费用

- 火警罚单出现时暂停。显示固定自付、追偿风险、时限和处理回执。稍后可从顶部提醒返回，超时由前台报保险。
- 罚单决定与结果跟随存档。只将自付额计入当晚费用，预测、利润明细和事件回顾都能查。经营界面与快速托管结算按同一口径处理。
- 新增追偿、超时、保险、存档、重复点击及暂停恢复的模拟和场景测试。

## 2026-12-15 — 33 · 整层图点地标，带着朝向巡店

- 一楼整层视图增加八个可点地标，加上前台共有九个去处。近看时按地点朝向摆正镜头。依旧允许从标牌上按下拖动。整层视图在小地图旁显示上方对应的方位。
- 起始开业巡店两个独立试玩者分别花 17 和 14 次操作，后者 7 次可完成三处跳转并回前台。根据反馈为东南区补了旅行团集合标识。
- 25 项 Unity PlayMode 通过。旋转后仍能点阅览室。整个过程暂停不推进，经理不移动。

## 2026-12-15 — 32 · 阅读、早餐和旅行团等候区

- 一楼西北改为带地球仪和长书桌的阅览室，东北增加咖啡机、点心架、早餐长桌与卡座，东南加入行李车、时刻牌和行李保管架。旧场景中预置的重复家具在运行时隐藏，保留地板、标识和员工后勤。
- 分区合批，无新增光源、碰撞体或寻路障碍。5 项画廊场景测试通过，包括三处主通道的宽度检查。
- 独立试玩者从前台找齐三个房间并返回，用 17 次操作。能分辨地球仪、摊开的书、咖啡、糕点与金色行李车，但点楼层上的说明牌没有反应。

## 2026-12-15 — 31 · 先试排，再确定今晚谁来接客

- 保洁先做退房还是先清废，显示为两个独立选项。保留已加急工单，正在做的任务不打断。排班总览同时显示白班、夜班、轮休、到岗数和工作积压。
- 点岗位试排。沿用实际排班算法，列出目标、可出勤人数、姓名、工资、保留白班后的夜班上限和打烊可接的排队单。夜班加薪、周末工资和整店工资分开核对。返回或切页不生效，不能连点旧报价重复应用。
- 两个隔离试玩单元分别签约 Gus、排 Pam 上夜班。根据反馈把「招聘员工」与夜班要求分开，并在试排上列出姓名和补贴。起始三名雇员已有稳定称呼，兼容老存档。
- 82 项模拟测试、30 项 Unity PlayMode 通过。读档后能核对 Pam 值夜 $104、整店 $303，撤销草案保持原班表。

## 2026-12-15 — 30 · 看得见的同事

- 点候选人先试算签约费、余款、白班人手、日工资与日利润变化，再确认签约。打开本人档案即可定位，档案分组分页。状态来自实际走动的员工，显示到岗、路上、打扫、清废或验房和对应楼层房号。查看员工时避开挡脸的房牌。
- 在场员工与档案按同一模型着装和生成头像。相同姓名与岗位在读取进度后造型稳定。保留岗位制服、动作与工具。
- 移除现场直接解雇，薪资和雇佣先查看影响再确认。走到电梯选择未开放楼层只打开扩建信息。
- 通过 41 项排班与员工模拟测试、18 项场景测试。第四天签约 Gus 现金 $2,995 → $2,897，日工资 $150 → $199。实际在 11:17 看到两名保洁分别负责 206 和 208。

## 2026-12-15 — 29 · 按目标派工，回头能找到人和进度

- 章节页可按缺口选二楼或三楼。批量支持精确增减、补齐目标和整层，扣除已派的清废和在建项目。回执显示实际房号、总趟数和首间可售时间参考。已派够时重进先看工程。每间房单独标出清废进度。
- 付费复原和批量装修先报价再确认，核对停业风险、补料、批量折扣和预留工资。可优先或只选故障房，房态或总价变化会拦住旧确认，超过八间免费清废也先核对工作量。
- 接待进度明确为今日累计，房费显示全店今夜合计，看房前提示可收委托金。单房报价纠正清洁验房后需要重新挂牌的错误说明。
- 同一第四天存档，两次独立试玩完成比较和派工分别用 15 和 5 次操作。210–214 共 20 趟，认出玫瑰花窗后读档仍为 19 趟。通过 50 项模拟测试、36 项场景测试，补完逐房进度后 7 项管理页测试通过。

## 2026-12-15 — 28 · 窗外有街景，庭院里有人读过的书

- 西庭院的藤架和长凳边留了一本翻开的书，东庭院的条纹伞下有茶桌和茶具。缩短路上地标，避免压到伞和藤架。街道两侧有八辆老式出租车、酒店接送车和布草车，共用三种模型。它们随经营暂停，不参与碰撞、寻路或接待计数。
- 没有待整备工单时，首页右上角直接显示到店预报、排队或缺房。待结房费移到进度行，取消重复的可住间数。现金热区与预报分开。
- 测过转弯净距、实际前进方向、菜单暂停、经营暂停、模型复用与通路，4 项场景测试通过。

## 2026-12-15 — 27 · 到客人夸过的地方看一眼

- 从收据去看房时，指定布置的订单按实际摆件取景，短暂标出两件实物。选对庭院或临街窗景，可同时看到客房和窗外。手动转动、平移、切换视图会解除特写。点击「看全房间」恢复经营视角。
- 特写复用当前可见区域，不加隐形按钮。存档保留整间房的位置，读档时不会困在一面墙前。
- 同订单实测 208 的画与镜子、204 的庭院，贵宾头像已区分。两笔小费和已验收委托共收 $344。39 项场景测试通过。

## 2026-12-15 — 26 · 贵宾专程来住老城艺廊

- 首间特色客房结过房费后，亲自接待时有机会遇到指定布置的客人。只从有同档空房的真实预订产生，须满足两件不同的实物和 8 分设计。选对时，预算客蕨叶与植物画另付 $8、商务客书架和阅读灯 $24、派对客旅行箱与地毯 $16、贵宾画作与黄铜镜 $36。正常房费、委托与小费分别结算。
- 主题试装、接待邀请、钥匙和收据说明收益。两组贵宾使用不同头像，领取已验收的委托明确显示现金增加，小费不计入预计日利润。
- 第四天真实接待复测，玩家选 208 和 204，现金多 $94，连续三单获一份材料。52 项模拟测试、23 项场景测试通过。

## 2026-12-15 — 25 · 接下一组，来不来得及

- 首页分开显示整备、故障、施工或停售、待复原。预计下一间可售房与待接组数可打开到店预报。房态页也能查预报，费用、筛选和房号跳转保留。
- 到店预报与前台共用放客时间，扣除取消和提前办理的订单。显示剩余排期、16 点前预计新到和备房、故障房号和每间房整备工单。按五间分页。供给按预计时间范围的较晚一端计算，仍受休息、任务改派及订单档位影响。
- 从工单到首页共用员工估时，修正并行清洁队列、验房次序及刚到岗的缓存。空房紧张时，经理可以接手排队靠后的房间。暂停时切换倍速只设置恢复速度。
- 一名独立玩家点了 11 次，查清两间故障，售出最后一间空房，正确区分已收小费和待结房费。根据反馈补齐余下的到店时间。29 项模拟测试、33 项场景测试通过。

## 2026-12-15 — 24 · 第四天接手酒店

- 今日目标、章节路线、成长档案各有自己的页面。清废、修房与翻新按本店实际房况推荐。点击进入对应房间，先看条件再决定。日结前满足条件只提示保持到打烊，验收通过才可以领奖。
- 四章共用日结的两组门槛。说明扩容前后容量、超额回款仅可找回 65% 和失窃风险。经营时可在收支页收回溢出款。成长档案展示真实入住、累计收款、首间复原、特色房首晚或翻新成绩及最长盈利纪录。
- 第四天同存档两名玩家先后试玩。改后能解释 210 房清废目标从 7/12 到 8/12，验房后才出售、约 $36/日扣佣收入和最终重开要求。34 项模拟测试、17 项场景测试通过。

## 2026-12-15 — 23 · 看得出住进哪一间

- 试装和实景共用按户型选位的床头窗、花园帷幔、书房百叶和艺廊彩玻璃。三款地面带有不同的细木镶嵌，补做蕨叶、花器和黄铜阅读灯。靠镜头的画框、镜子及挂钟随墙隐去，选中编辑时仍可操作。
- 工作室识别这份草稿是否还在使用坏床或坏卫浴。仅布置仍封房的方案付款前先提醒。在工作室替换损坏的必需品，房态当场转回待打扫。清洁验房之前不会误售。
- 48 项设计与委托模拟测试、16 项实机测试通过。用暂停的 202 实测老卫浴故障，试装并换为翻新卫浴后客房已排队待清洁。

## 2026-12-15 — 22 · 先看三间样板房，再动手布置

- 客房设计分成风格试装、自由布置、我的方案与设计委托。三套样板逐间报价，展示客群、设计分、购置和饰面、预计委托。只有选中物件才展开旋转、换色和移除。
- 从同一份未付款草稿试装不同风格，避免叠加购置。移动或添置物件后的设计可以作为下一轮试装起点。布局放不下时不再静默省去必需摆件。报价与模型同次更新。付款后回到对应实景和清洁选项。
- 修正首住回顾和工作室试装后，工作室单测 8/8，关联经营页面与接待组合 21/21 通过。

## 2026-12-15 — 21 · 特色房从设计到第一笔房费

- 工程页首屏直接进入特色房设计。主线会追踪已达标的房间、服务状态、真实入住和当晚结算。已在翻新则显示交付时间。解决入住后又被带到别的空房去装修的问题。
- 交钥匙和验房时展示设计分和房间名字。房卡中可查看并一起领取该房间通过验收的委托，沿用原来的收款记录，次日账本不会再次发放。回顾里保留首次特色房的当晚设计分、房价、满意度和实收。
- 44 项模拟测试和 23 项 PlayMode 通过。第三天的隔离存档实测包含 201 入住、领取 $400 设计奖励和次晨核账。

## 2026-12-15 — 20 · 经理自己走到房门口

- 走动模式点平面图、门牌和可用楼层，会按实际路径走，跨层时去电梯，停在房外等刷卡。能在暂停时选路，点「继续」才出发。底栏显示剩余距离、乘梯和到达状态。中途可取消或改道。前台按钮和 H 在走动时带经理回柜台。
- 走动用黄色点线、落点、头顶标签和目标门牌标明位置。经过其他房间不再误弹刷卡。转动镜头保留跟随，对着遮挡视线的门板会暂时看透，门不会被打开。门前卡片可选刷卡或留在门外。共用的交互面板按正文和按钮行数适配高度。
- 补充了将经理送到 204 门口、转身、返回大堂的回归测试。检查暂停规划、路途取消、未开放楼层、误弹提示、标签和门板还原。展柜测试独立切回一楼再检查，避免继承上一项的楼层。
- 四组 PlayMode 首轮 31/32。修正展柜测试前置条件后，以相同组合重跑 32/32 通过。

## 2026-12-15 — 19 · 每一把钥匙背后有住客

- 依据真实订单的身份与客群呈现房内随身物品。林女士有与她本人共用模型的帽子和绿箱，还有一本画着旅馆的速写本。另有相机与地图、耳机与唱片、笔记本电脑与公文包、珠宝与行李箱。换客、退房、家具损坏都按当前房态刷新。
- 原有布局里按需摆开折叠桌，工作室自定义布局保留既有摆设，不额外占用地面。修复整组窗框位置让窗帘离开卫生间。床旧化着色不再影响帽子。
- 缩放到近景后，房号和房态定位在门上。整层鸟瞰保留房间中心的标识，聚焦单间后靠底部房卡说明。新测试覆盖四向点门牌、100 间窗帘和灯、持续在住时换客。
- 客房与镜头第一轮 26 项中 24 项通过。修复特写重复标签、旧模式字牌朝向后，新增 1 项并重跑关联 3 项均通过。

## 2026-12-15 — 18 · 回信留在纪念册，回访房可辨认

- 昨日账本的回顾先展示林女士两次房费，说明按满意度结算的差额。领奖后回信留在原位，可在酒店目标页的纪念册重读。领奖时余额随存档保存。旧档缺少初住评分时只显示真实差额。服务明细默认收起。
- 选房能辨认回访房，改派前二次确认，仍可直接改选其他房间。前台只在匹配分数相同时优先留出回访房。未改变房量、已售预订、收费或奖励。亲自接待明示基础小费、连续匹配与展柜加成。
- 清洁、验房期间可从回访信与房卡重开工单，查看预计可住时间及调整优先级。回访房标注等待原因，初住和回访按真实在住订单确认身份。
- 模拟测试 22 项通过。账本与管理页点击 6 项通过，账本和经理接待相关 12 项通过。第二天隔离回放覆盖误点、重新选房和 $71 入账。

## 2026-12-15 — 17 · 老店主的字条和前台展柜

- 在免费清废的房间里找回旧物。五种废墟对应五件展品。根据字条点选三维模型，找错可重试，退出不扣次数。每天找回一件，抵一次清废工作，之后每次亲自选对客房，小费多 $1，五件封顶。
- 前台实际陈列，点击实景展柜或从成长档案查看出处和下一件线索。收集、清废和小费随存档保留，取消或读档不会重复领奖。修正寻找弹窗后的背景进度和路人占用洗手间入口的问题。
- 22 项模拟测试通过，28 项大堂、客房、接待和经营运行测试通过。独立玩家 8 步完成寻物并追到下一件，实测次日三连小费由 $68 增加为 $71，6 位客人全部入住。

## 2026-12-15 — 16 · 从废墟到可入住

- 在房间和客人来信中直达复原工单，显示保洁在忙哪间、是否在路上、本趟进度、清洁、验房和预计可住时段，另列回访条件。可调高或撤销单间优先级，排班显示哪个优先工单排在常规顺序前面。保留进行中的工作。
- 清废结束即交接清洁，工单跟到可售。取消会二次确认，并撤掉该房的优先标记及未完清废任务。清废、清洁、验房均不收费。
- 中途读档恢复接手前住客的退房排程，新档保留剩余秒数，旧档按顺序补排。过夜预订和连住客由入住记录独立结算。
- 8 项退房测试、24 项运行测试通过。独立新玩家 14 次点击完成接待三单、回信、优先派工和查排班。用同一份 08:08 存档交叉验证普通和优先两种估时。

## 2026-12-15 — 15 · 第一把钥匙

- 开局先接待第一位客人。任务条、底部邀请、柜台选房和旅客本人均可进入接待。等候角色只在开门后出现，交钥匙后由同一人带着行李前往客房。大堂路人分配不同停留点。
- 选房后向玩家交付收据，说明选择理由、本次小费、累计小费、今晚待结与现金。预约在先时区分初住与回访。最后一单可直达回访房或邀请，工单优先于扩建设施建议。
- 操作回执利用管理页标题区，减少浮字与方案重叠。改正初住结束后再次弹出锁价信息的情况。
- 20 项接待、角色、经营和端到端运行测试通过。隔离局验证首日 $68 小费、1 份材料、$240 待结实收口径和回访预约。

## 2026-12-15 — 14 · 楼层找房与客房收益

- 首页统计可入住、在住、整备施工、待复原，翻新记录单列。显示新入住、预计到店和待结金额。全店房态与两层平面图共享暂停和返回，地图方向与默认整层视角一致。房号采用单行、独立图例和分层切换。
- 整层实景标出已开放房号及房态。点房号进入对应客房，从标签起拖也能平移。远景前台可点。空白局清除上一次运行的展示状态，有存档按存档恢复。
- 客房卡拆分挂牌、房费、预估佣金和扣佣后收入，空置无房费。复原页按同一入住率比较手动挂牌情景与回收本次支出的营业天数，实际业绩受入住、渠道和固定开支影响。
- 21 项 EditMode 和 17 项 PlayMode 测试通过。短屏及模拟刘海屏查看房态、平面图、楼层房号和复原报价，无文字溢出。另用隔离局验证三楼保存重载。

## 2026-12-15 — 13 · 旋转、整层找路与前台

- 场景主栏增加常驻的楼层与位置、前台、旋转、按场景改变名称的看房或整层按钮。界面小图用方向箭头和视野范围表示当前位置。菜单放在标题区。暂停和继续用动词标明，规划时保留恢复速度。
- 单击旋转 90°，镜头页可微调 45°。右键拖动、Q/E、双指旋转保留。前台按钮、1F 楼层选择、远景点前台及 H 键直接对准柜台。只调视角，经理不会跟着跨楼层移动。
- 展示整层时收起房卡。整层初次拖动随手指放大，离开房间解除选择并保留回到原房的入口。相机在远景限制楼外空间。修正走动模式返回经理按钮与时间控件的重叠。
- 镜头、排班和活动 18 项 PlayMode 测试通过，覆盖 350 房连续四次旋转，逐帧核对房间边角在可用画面中。

## 2026-12-15 — 12 · 会说话的房态与大堂后勤

- 破败房关闭室内灯和门侧壁灯，收起正常陈设。废弃浴池、塌床等五种场景可镜像，清废过半和开工后收拾废料。营业客房按房间分配四套软装，入住、退房、清洁、验房和报修有不同实物线索。旧网格的门窗方向按现场校准。
- 南侧休息室接入储物、办公室、茶水与布草区。入口门廊回到街边。前台以红毯、铃铛和双语标牌定位。增补不可通行的固定家具范围。镜头绕到店名背面时隐藏反字，俯瞰标牌随方向保持正读。
- 新场景初始化和销毁清空选中房间，避免回到大厅时遗留其他楼层的房卡。增加全楼窗灯、遮挡、房态道具、员工寻路和楼层切换测试。

## 2026-12-15 — 11 · 经营菜单分组与投资对比

- 酒店固定目标、收支、贷款和托管四页，顶部现金或预计利润直达收支，预测和结算分列。房价、员工、客房各有独立页签。客房按层筛选，每页 6 至 8 间。
- 本店投资先显示三种设施的开销、要求和差额，单间工程不再混入。设施需核对后付款，两个扣款入口都拒绝重复购买。街区地图可打开六家分店对照表，分店显示营收减费用的净额。
- 经营卡片按实际文字测量高度，人员状态放入员工档案，外观按家具位置选择。加入收支、页面翻动、报价确认与扣款的运行测试。
- 无历史玩家在隔离局用 9 次点按查清当日亏损、扩建与最便宜分店，无滚动。720 × 1280 游戏画面和 1170 × 2532 设备模拟器复核。经营、街区和酒店主流程 15 项 PlayMode 测试通过。

## 2026-12-15 — 10 · A morning ledger you can act on

- Separate payments, a reconciled statement and guest feedback. Keep the three main actions on screen with a cash forecast, optional payroll settings and a clear next step for each refund.
- Show tips that already reached cash and distinguish yesterday's deposit from the current safe balance. Keep transaction receipts away from the next button.
- Apply the payday of the shift that just closed, even across a weekly rollover or save reload. A missed payday counts once when the owner makes a partial payment.
- Exercise payment hit targets, refund gating, reloading and weekly payroll in automated tests.

## 2026-12-14 — 09 · Garden teas, piano recitals and event ticketing

- Compare two live venues and two ticket prices. See the seat limit, local demand, referrals, break-even point and margin before committing to a single 60-minute event each day.
- Serve day visitors without creating hotel occupants. New check-ins can fill seats until the event ends. Include ticket proceeds and the venue fee once in the nightly settlement and in the operations forecast.
- Reopen 1, 4, 8 and 16 distinct rooms to expand future events from four seats to eight. Bring both venues to life and sell twelve tickets to attract a regular visitor to each future event.
- Autosave confirmed bookings immediately while preserving the original camera view. Music fades into an original piece for each venue for the duration of a performance, respecting the music preference.
- Reserve the full height of the room card throughout its entrance animation to keep the camera steady on room selection and when returning from a venue.
- Frame the audience on portrait displays and fill the far side of the avenue with tiled paths, awnings and low shopfronts. The market scenery shares one non-interactive mesh.
- Give the courtyard and piano lounge their own temporary furnishings and company of performers. Celebrate great service, ticket sales and restored rooms with lightweight feedback that also works during planning.

## 2026-12-14 — 08 · Hand out keys and put empty rooms back on sale

- Greet up to three actual reservations per day. Compare outlook, condition and distance from the hall. Revalidate the room, preserve queue order and the locked contract, and let staff handle the rest.
- Match preferences for immediate $12 / $20 / $36 tips, a first-night satisfaction bonus and one renovation supply on a perfect shift if storage permits. Save the streak and show the settled room bills separately in the morning.
- When stock is tight, complete one personal turnaround per day on an unassigned room. Three markers follow the room furnishings. Finish all three to put the room back on sale or cancel without spending the daily turn.
- Suggest the next ruined room after the opening shift. Label inherited occupancy, make walk mode discoverable and clear remote room actions when returning to the manager.
- Add booking, reload, stale action, queue, night settlement and on-screen turnaround coverage.

## 2026-12-14 — 07 · Guest portraits and a furnished hotel

- Rebuild guests and staff with individual faces, tailoring, work tools and articulated movement. Freeze poses on the same frame a menu opens. Share geometry across repeated visits.
- Furnish the entrance, piano lounge, both wings, courtyards and guest-floor landings. Add linen and ceramic details, worn rooms, street trees and distant wayfinding plaques.
- Check floor visibility, batching, passage clearance, portrait and accessory reuse. Measure room visibility on screen instead of relying on a fixed zoom.

## 2026-12-14 — 06 · Room keys and the hotel ledger

- See vacant, occupied, unrestored and never-refitted rooms from the lobby. Open the ledger, filter 100 keys, and visit a room without moving the manager.
- Fit the room between the actual safe-area controls and the room sheet. Switch between a cutaway, overhead and the whole floor. Keep the pointer anchored during zoom and check paths before sending the manager.
- Deduct payroll, operating costs, interest and commissions. Use the locked nightly rate and channel for guests who have actually checked in. Exclude unbilled occupants and construction from the forecast.

## 2026-12-14 — 05 · Tie expansion credit to working rooms

- Base normal bank borrowing on rooms in operation and their completed upgrades. Blocked rooms and unfinished work can only secure a small working-capital line against the remaining asset value. The $10,000 ceiling is reduced by weak credit, previous draws and existing debt.
- Share the credit calculation between the bank, rescue guidance and loan confirmation. Save the drawn balance and release it when principal is actually repaid. Rescue-contract payments take priority.
- List fresh clearing candidates separately from jobs already underway. Show stock, material shortfall and downtime for a batch before quoting the cost.

## 2026-12-14 — 04 · Rebuild the hotel in chapters

- Choose a route after three profitable days. Reopen working rooms or specialise in a smaller renovated inn. Four closing inspections unlock free, permanent safe upgrades. Earned upgrades survive damage, saves and offline operation.
- Warn about dwindling usable stock at closing and prioritise the rescue desk on return. Collect the safe, see the actual 65% overflow recovery, catch up on wages, use a warranty, review free cleanup or quote a batch of blocked rooms directly.
- Preview the total debt and extra daily interest before borrowing. If the hotel is completely blocked and out of money and credit, review a single rescue contract for six standard renovations plus accrued payroll. Funds go directly to contractors and staff. Further borrowing is blocked until the advance has been repaid.
- Keep room labels current while planning is paused. Preserve the district map and the original hundred-room grand reopening as independent goals.

## 2026-12-14 — 03 · Run a three-post reception

- Split the team desk into shifts, hiring and staff records. Recruit receptionists, rotate daytime shifts, assign night cover and see how wages and live coverage respond. Receptionists must reach the counter before they can work.
- Time the actual wait from arrival, even across a mid-queue save. Night staff now handle waiting reservations before no-shows are counted. Morning reports distinguish average wait from peak wait. The 14-day reference ledger reflects the change to real waiting times and a base service rate of seven per hour.
- Lead visitors through the gallery and doorway of their own room on both floors. Guests pause briefly at the door while it opens.

## 2026-12-14 — 02 · A postcard from Ms Lin

- Invite the first guest back for an opening night or prepare a signature room in the studio. Follow the same visitor on the hotel floor, keep her letter and collect a one-time souvenir grant after her return. Existing bookings come first.
- Protect earned design commissions when a guest takes a finished room. Offer one complimentary service for the first restored room, then show the time, price and risks of repairs and temporary patches.
- Dress the lobby with a working inn's guest book, bell, drawers, luggage and brass sign. Reframe the opening camera, soften linen and give each department its own uniform. Group active staff tasks and keep progress clear of notifications.
- Keep the story, design receipts and service history through saves, including older hotels without this chapter.

## 2026-12-14 — 01 · Room work and front desk recovery

- Review the actual furniture and quality a renovation will deliver, compare the plans and see the cost of missing materials, remaining wages and booking exposure before paying. Choose the batch size and plan separately.
- Queue free clearing from a ruined room, track each housekeeping trip and confirm before discarding progress. A room can no longer be cleared and rebuilt at the same time.
- Resolve overbookings from the live desk. Find an available room at the agreed rate, arrange compensation or turn down a booking. At closing the desk uses free rooms first and never spends cash without consent.
- Show check-ins and unsettled room charges as the day progresses. Keep incident counters through a save and reload.
- Give the hotel menu a full-bleed illustration with safe controls, legible goal guidance and new navigation icons. Keep the room studio backdrop under the device cutouts.

## 2026-10-30 — Custom room design studio

- Added a full 3D room workspace with actual model thumbnails, furniture dragging, quarter-metre snapping, rotation, visual variants, undo/redo, orbit and zoom controls, plus responsive portrait/landscape UI.
- Added 14 modeled decorations, seven wall finishes, six floor finishes, four lighting moods and two original framed paintings. Designs replace the real room's shell and furniture poses, including mirrored and rotated rooms.
- Added preview-first atomic checkout, itemised costs and recycling, storage/reuse of replaced furniture with wear intact, and restrictions for occupied/cleaning/construction rooms. Geometry checks preserve entry and circulation; live objects carve navigation obstacles.
- Added named four-slot blueprints, cross-room copying, three style starters, bounded quality and guest-segment benefits, and four saved one-time design commissions that require a guest-ready room.
- Added an authored lobby design workbench, room action entry, operating handbook guidance, selected-room name labels and unscaled placement feedback.
- Made painting catalogue cards display their original artwork directly, and preserved the aspect ratio of every product preview.
- Added 38 simulation/EditMode checks and seven scene interaction tests. Isolated scene tests from real save files and their morning-report state. Verified 840 EditMode, 35 PlayMode and 518 standalone simulation tests.

## 2026-10-22 — Courtyard hotel floor plan

- Replaced the 125-metre strip with four 12-room wings and two garden-end rooms on each guest floor, connected by central and outer circulation loops.
- Aligned all seven 86 × 40 floor plates, lift shafts and structural columns; added genuine upper light wells and shared ground-level courtyard gardens.
- Expanded the ground floor with distinct reception, reading/lounge, café seating, group waiting and southwest staff/storage zones. Moved linen facilities into enclosed alcoves outside the through corridors.
- Rebuilt room/door/decor transforms, navigation and editable floor prefabs. Made door-side presentation and furniture independent of world-axis position.
- Replaced the room grid with a spatial navigation map, added whole-floor camera overview and migrated legacy manager/camera positions without changing hotel economics or room identities.
- Directed housekeeping replenishment to the guest-floor linen room and restarted personal-break timing after returning to the post, avoiding repeated break trips after longer journeys.
- Passed 802 EditMode, 28 PlayMode and 480 simulation tests, including all room paths, linen approaches, courtyard voids and physical room cleaning.

## 2026-10-22 — Director experience

- Made remote hotel direction the default: select whole rooms, inspect staff across floors and prioritize cleaning/inspection without walking the manager to every action. Kept personal movement as a separate Walk mode.
- Added orbit, zoom, overhead view, desktop and touch gestures, floor selection and an overview of all 50 rooms per guest floor.
- Added planning pause and 1×/3×/6× speed controls, compact room action cards, camera-facing room labels, selection outlines and adaptive wall cutaways.
- Persisted camera framing, control mode and the service priority queue without changing existing economic progress.
- Validated 796 EditMode, 22 PlayMode and 480 simulation tests, including input gestures, overhead label readability, service queue order and cross-floor staff inspection.

## 2026-10-22 — Room door clearances

- Replaced wall-parallel sliding doors with solid wood doors that swing inward from an inset hinge, clearing corridor walls throughout the opening animation.
- Added clearance around each door leaf, thicker projecting frames, wood panels and brass handles; updated the scene and both editable guest floor prefabs.
- Shared the decorative meshes and prevented duplicate artwork when updating linked floor instances.
- Verified all 100 doors at seven opening angles, manager swipe-and-enter navigation, 13 PlayMode tests and 788 EditMode tests.

## 2026-10-22 — Hotel district map

- Replaced the Empire tab's entry with an original illustrated neighbourhood containing seven clickable hotel locations, ownership markers, selection animation and expansion routes.
- Added unique property purchases and branching prerequisites: Station House opens the market and canal routes; Riverside Grand needs both branches.
- Connected hotel detail cards to cash, running costs, seasonal net income, daily settlement and purchase autosaves. Kept the existing home renovation and facility controls accessible.
- Added stable saved site IDs and migration for existing portfolios, including portfolios larger than the map, without losing owned properties or income.
- Verified 788 EditMode, 11 PlayMode and 480 simulation tests.

## 2026-07-14 — The Living Hotel

The day/night cycle became real, and the UI started telling the truth.

### Added
- **Overnight stays & morning checkout wave** — guests now sleep the night; when the hotel opens each morning, yesterday's guests check out one by one, settling their nightly bill and handing housekeeping its morning workload. Mornings with no overnight guests (fresh boot / loaded save) open with a few pre-dirtied rooms so the cleaning loop always has a day.
- **Day-to-day flow** — "Continue to Next Day" on the P&L summary now actually rolls the calendar, reopens the doors, and fires the checkout wave.
- **Live Front Desk data** — the active-guest card binds to the real demand system (guest type, preferences, live wait timer, mood that sours as they wait), with an empty state showing the next arrival countdown. The waiting strip renders the actual incoming-guest queue with per-type portraits.
- **Room state badges** — every room tile carries a color-coded state strip (READY / DIRTY / OCC / CLEAN / INSP) with the room photo kept readable underneath. Colorblind-safe: state is always spelled out in text.

### Fixed
- Choose-room list rebuilt as a proper scroll list (rows used to overflow the modal).
- Disabled action buttons now *look* disabled, with a reason ("READY · nothing to clean").
- Day-end summary: overlapping lines respaced; net profit renders green, loss red.
- Guests-served counter no longer accumulates across days; overnight guests can no longer be charged twice.
- Economy core self-heals if initialization order ever breaks (post-crash resilience).

## 2026-07-11 — Multi-Staff Economy (Phase 6)

Hiring became real: a second housekeeper is a second pair of hands.

### Added
- **StaffCrew** — the payroll roster drives live worker instances in the scene. Hire someone and they walk in; fire someone and they finish their current room before leaving (ADR 0008, superseding the single-worker cap of ADR 0004).
- **"Do It Yourself"** — the boss can cover one vacant role at a time: free, but half speed. Understaffed play means *you* are the bottleneck.
- **Tiered nightly revenue** — room income = renovation-tier rate × stay match quality (great matches tip, complaints pay less).
- **★ Reputation** — a rolling 1–5★ score built from recent stays, the foundation for reputation-driven guest volume.
- Interest-rate rebalance (0.15% → 0.05%/day) so the early game is survivable.

### Fixed
- Check-in was never wired in the new UI shell — choosing a room now actually checks the guest in.
- The operating day now auto-starts (it used to sit in preparation forever).

## 2026-06-19 — Economy Foundations (Phases 1–5)

Built test-first: the economy landed with a full EditMode suite.

### Added
- **Payroll & daily P&L** — staff wages settle at day end into a ledger modal.
- **Finance** — the hotel starts $183,000 in inherited debt; daily interest, hotel valuation, and a value-backed credit line for borrowing and repayment.
- **Staff** — attributes (speed / quality / stamina), personality traits, morale, raises; a deterministic hiring-candidate generator driven by archetype configs.
- **Renovation** — per-room tiers (Old → Basic → Better) with cost, build time, and batch discounts; renovated rooms raise both nightly rates and hotel valuation.
- **Manager Office** — an in-game hub with Finance / Staff / Renovation panels wired to the live systems.
- **Save system** — single-slot JSON autosave of economy progression at day end, plus editor tooling.

## 2026-06-15 → 2026-06-17 — Vintage UI Shell

- Recruiter-ready portrait UI: hero banners, dark-wood top bar, cream/gold vintage theme (ADR 0007), restyled cards and modals across Front Desk / Rooms / Lounge.
- First public screenshots and README.

## Earlier — Core Prototype

- Front desk & guest queue with preferences and patience states.
- Per-room day-cycle state machine (dirty → cleaning → inspection → ready) with a single housekeeper/inspector bottleneck as the core tension.
- The Lounge café loop: drinks, cup inventory, dishwasher.
- Three-phase day structure, scoring, achievements scaffolding.
