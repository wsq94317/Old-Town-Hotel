# Changelog

All notable changes to **Old Town Hotel** are documented here, newest first.

---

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
