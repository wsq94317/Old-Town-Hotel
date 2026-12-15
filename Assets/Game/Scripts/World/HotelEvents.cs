using System;
using System.Collections.Generic;

// M4 事件池（纯 C#）：事件定义表 + 每日排程逻辑。
// 用代码表而非 ScriptableObject——夜间迭代快且全可测；正式内容管线再迁 SO（假设已记录）。
public enum EventAnchor { FrontDesk, Lounge, RandomOccupiedRoom, Restaurant, Casino, Gym, Pool }

public enum EventSpecial { None, RaiseRandomStaff, RefuseRaiseRandomStaff }

public readonly struct GameEffect
{
    public readonly int Cash, Satisfaction, StaffMorale, Prestige;
    public GameEffect(int cash, int satisfaction, int staffMorale, int prestige)
    { Cash = cash; Satisfaction = satisfaction; StaffMorale = staffMorale; Prestige = prestige; }
}

public sealed class EventOption
{
    public readonly string Label;
    public readonly GameEffect Effect;
    public readonly EventSpecial Special;
    public readonly string Story;
    public EventOption(string label, GameEffect effect, string story, EventSpecial special = EventSpecial.None)
    { Label = label; Effect = effect; Story = story; Special = special; }
}

public sealed class HotelEventDef
{
    public readonly string Id, Title, Blurb;
    public readonly float MinHour, MaxHour;   // 触发时窗（游戏小时）
    public readonly EventAnchor Anchor;
    public readonly EventOption[] Options;
    public HotelEventDef(string id, string title, string blurb, float minHour, float maxHour,
                         EventAnchor anchor, params EventOption[] options)
    { Id = id; Title = title; Blurb = blurb; MinHour = minHour; MaxHour = maxHour; Anchor = anchor; Options = options; }
}

public static class EventCatalog
{
    public static readonly IReadOnlyList<HotelEventDef> All = new List<HotelEventDef>
    {
        new HotelEventDef("health_inspector", "HEALTH INSPECTOR!", "A man with a clipboard and zero joy has arrived.",
            10f, 16f, EventAnchor.FrontDesk,
            new EventOption("Slip him $60", new GameEffect(-60, 0, 0, +1),
                "He pocketed it and rated you 'surprisingly sanitary'."),
            new EventOption("Let him inspect", new GameEffect(0, -2, 0, 0),
                "He found a sock behind the lounge. Nobody claims the sock.")),

        new HotelEventDef("guest_fight", "GUESTS ARGUING", "Two guests are re-enacting a divorce in the lounge.",
            11f, 20f, EventAnchor.Lounge,
            new EventOption("Break it up", new GameEffect(0, +1, 0, 0),
                "You separated them with the authority of a substitute teacher."),
            new EventOption("Sell popcorn", new GameEffect(+15, -2, +3, +1),
                "You charged spectators. The staff respects the hustle.")),

        new HotelEventDef("influencer", "INFLUENCER CHECK-IN", "Someone with 2M followers and a selfie stick appears.",
            10f, 15f, EventAnchor.FrontDesk,
            new EventOption("Comp EVERYTHING", new GameEffect(-HotelSim.FeatureCost, +5, 0, +1),
                "She posted 'HIDDEN GEM!!'. Your phone hasn't stopped since."),
            new EventOption("Treat her like anyone", new GameEffect(0, -1, +2, +1),
                "She posted 'staff unbothered. iconic.' Somehow that's good.")),

        new HotelEventDef("bed_incident", "THE BED INCIDENT", "Room service reports a... situation. A damp situation.",
            9f, 18f, EventAnchor.RandomOccupiedRoom,
            new EventOption("Charge a cleaning fee", new GameEffect(+40, -2, 0, 0),
                "He paid. In coins. All coins."),
            new EventOption("Pretend it never happened", new GameEffect(0, +2, -5, 0),
                "Housekeeping saw things they cannot unsee.")),

        new HotelEventDef("raise_demand", "PAYDAY MUTINY", "A staff member wants a raise. They brought a folder.",
            13f, 19f, EventAnchor.FrontDesk,
            new EventOption("Give the raise (+$5/day)", new GameEffect(0, 0, +10, 0),
                "They framed the pay slip. Payroll weeps quietly.", EventSpecial.RaiseRandomStaff),
            new EventOption("Quote 'market conditions'", new GameEffect(0, 0, -10, 0),
                "They quoted the union. Nobody has a union. Yet.", EventSpecial.RefuseRaiseRandomStaff)),

        new HotelEventDef("drunk_lounge", "A DRUNK IN THE LOUNGE", "He's singing. It's not bad, but it's 2 PM.",
            12f, 21f, EventAnchor.Lounge,
            new EventOption("Escort him out", new GameEffect(0, +1, 0, +1),
                "Out he went, mid-chorus. The lounge applauded."),
            new EventOption("Free coffee, no questions", new GameEffect(-10, +2, +2, 0),
                "He sobered up and tipped you a full life story.")),

        // ── 设施时段事件（4F 餐厅 / 5F 健身房 / 6F 赌场 / 7F 泳池，锁着不排） ──
        new HotelEventDef("burnt_breakfast", "BREAKFAST IS ON FIRE", "The chef burned the eggs. All of them. Somehow.",
            6f, 10f, EventAnchor.Restaurant,
            new EventOption("Comp breakfast", new GameEffect(-30, +2, 0, 0),
                "Free toast for everyone. The chef swears it's 'smoked'."),
            new EventOption("Serve it anyway", new GameEffect(+10, -3, 0, 0),
                "One guest called it 'cajun'. The others called lawyers.")),

        new HotelEventDef("mystery_lunch", "MYSTERY LUNCH SPECIAL", "Nobody knows what's in today's stew. Including the chef.",
            11f, 14f, EventAnchor.Restaurant,
            new EventOption("Pull it from the menu", new GameEffect(-20, +1, -3, 0),
                "The chef took it personally. The stew took it worse."),
            new EventOption("Rebrand as 'Chef's Secret'", new GameEffect(+40, -2, +2, +1),
                "Sold out in an hour. Two guests are missing.")),

        new HotelEventDef("dealer_cheat", "DEALER CAUGHT CHEATING", "Your own dealer is palming chips. Bold.",
            14f, 19f, EventAnchor.Casino,
            new EventOption("Fire on the spot", new GameEffect(0, +2, -5, +1),
                "Marched out through the lobby. The chips fell out of his sleeve."),
            new EventOption("Take a cut", new GameEffect(+120, -1, 0, -1),
                "You are now business partners with a criminal. Congrats.")),

        new HotelEventDef("high_roller", "HIGH ROLLER AT TABLE 3", "He's betting like the money is fake. Maybe it is.",
            19f, 23f, EventAnchor.Casino,
            new EventOption("Comp him a suite", new GameEffect(-80, +3, 0, +2),
                "He tipped the dealer a car. Not a toy one."),
            new EventOption("Check the money", new GameEffect(0, -1, 0, +1),
                "Real, offended, and leaving. At least it was real.")),

        new HotelEventDef("coach_too_intense", "COACH BROKE A GUEST", "Morning bootcamp made someone cry. Publicly.",
            6f, 10f, EventAnchor.Gym,
            new EventOption("Comfort the guest", new GameEffect(0, +2, 0, 0),
                "You held a grown man while he whispered 'burpees'."),
            new EventOption("Praise the coach", new GameEffect(0, -1, +5, +1),
                "The coach framed your quote. The guests fear Tuesdays now.")),

        new HotelEventDef("muscle_contest", "IMPROMPTU FLEX-OFF", "Two guests are comparing biceps. Loudly. Shirtlessly.",
            14f, 19f, EventAnchor.Gym,
            new EventOption("Judge it officially", new GameEffect(+25, +2, 0, +1),
                "You charged admission. Culture happened."),
            new EventOption("Break it up", new GameEffect(0, -1, 0, 0),
                "They united against you. New friendship unlocked, apparently.")),

        new HotelEventDef("pool_incident", "INCIDENT IN THE POOL", "The water is... warmer in one corner. Nobody's confessing.",
            14f, 19f, EventAnchor.Pool,
            new EventOption("Close pool for cleaning", new GameEffect(-40, +1, -2, 0),
                "One hour of chlorine and shame."),
            new EventOption("Announce 'heated corner'", new GameEffect(0, -3, +3, 0),
                "Marketing genius or health hazard. History will judge.")),
    };
}

// A service call belongs to one business day. Its response window runs
// from the scheduled minute, even if the player was not at the hotel.
[Serializable]
public struct ServiceCall
{
    public string id;
    public int day, minute, room;
    public bool received, closed;
    public int Deadline => Math.Min(minute + 120, SimClock.DayEndMinute);
    public bool InWindow(int today, int now) => !closed && today == day && day > 0
        && !string.IsNullOrEmpty(id) && minute >= SimClock.DayStartMinute && now >= minute && now < Deadline;

    public HotelEventDef Definition()
    {
        foreach (var entry in EventCatalog.All)
            if (entry.Id == id) return entry;
        return null;
    }

    public static ServiceCall Plan(int day, int seed, Func<EventAnchor,bool> available)
    {
        var candidates = new List<HotelEventDef>();
        foreach (var def in EventCatalog.All)
            if (available(def.Anchor)) candidates.Add(def);
        var rng = new Random(unchecked(seed + 7919 * (day - 1)));
        var order = EventScheduleLogic.ScheduleForDay(candidates,rng);
        if (order.Count == 0) return new ServiceCall { day=day, closed=true };
        int start = (int)Math.Ceiling(order[0].TriggerHour * 60);
        return new ServiceCall { id=order[0].Def.Id, day=day,
            minute=Math.Max(SimClock.DayStartMinute, Math.Min(SimClock.DayEndMinute-30, start)) };
    }
}

public readonly struct ScheduledEvent
{
    public readonly HotelEventDef Def;
    public readonly float TriggerHour;
    public ScheduledEvent(HotelEventDef def, float hour) { Def = def; TriggerHour = hour; }
}

public static class EventScheduleLogic
{
    public static List<ScheduledEvent> ScheduleForDay(IReadOnlyList<HotelEventDef> catalog, Random rng)
    {
        // 每天 1-2 件。原为 2-3 件，试玩反馈"忙不过来"：随机事件会叠在
        // 投诉、家具故障警报和前台队列上面，事件应该是调剂不是第二份全职工作。
        int count = 1 + rng.Next(2); // 1 或 2
        var pool = new List<HotelEventDef>(catalog);
        var result = new List<ScheduledEvent>();
        for (int i = 0; i < count && pool.Count > 0; i++)
        {
            int pick = rng.Next(pool.Count);
            var def = pool[pick];
            pool.RemoveAt(pick);
            float hour = def.MinHour + (float)rng.NextDouble() * (def.MaxHour - def.MinHour);
            result.Add(new ScheduledEvent(def, hour));
        }
        result.Sort((a, b) => a.TriggerHour.CompareTo(b.TriggerHour));
        return result;
    }
}
