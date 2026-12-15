using System;
using System.Collections.Generic;

public sealed partial class HotelSim
{
    // Reservations are processed first. For the walk-ins that follow, value
    // four possible guest mixes without drawing from the real guest RNG.
    // Each scenario has its own keys, so one premium room can't sell twice.
    private sealed class WalkInPreview
    {
        private readonly HotelSim _sim;
        private readonly SegmentMix _mix;
        private readonly float _ratio;
        private readonly List<RoomCandidate>[] _options = new List<RoomCandidate>[4];
        private readonly RoomRequest[] _requests = new RoomRequest[4];
        private readonly int _invited;

        internal WalkInPreview(HotelSim sim, List<int> keys)
        {
            _sim = sim;
            int day=sim.Clock.CurrentDay;
            _ratio=sim.Pricing.PriceRatioFor(day);
            _mix=DemandModel.SegmentMixFor(_ratio,PricingPolicy.IsWeekend(day));
            var bands=sim.OfferedBands();
            _invited=sim.Postcard.invited && sim.Postcard.visitDay==0 ? sim.Postcard.targetRoom : 0;
            for (int i=0; i<4; ++i)
            {
                var segment=(GuestSegment)i;
                _options[i]=new List<RoomCandidate>(keys.Count);
                _requests[i]=new RoomRequest(BookingGenerator.PreferredBandFor(segment,bands),segment);
            }
            foreach (int n in keys) Add(n);
        }

        internal void Add(int number)
        {
            var tier=_sim.Rooms.At(number).tier;
            float delivered=_sim.Furniture.DeliveredQuality(number);
            bool first=_sim.FirstSalePriority(number);
            for (int i=0; i<4; ++i)
                _options[i].Add(new RoomCandidate(number,tier,delivered,
                    _sim.Furniture.SegmentAppeal(number,(GuestSegment)i),false,true,first));
        }

        internal float Sell(int wait, int fixedRoom, int fallback)
        {
            float expected=0;
            for (int i=0; i<4; ++i)
            {
                var options=_options[i];
                int room=fixedRoom;
                if (room==0) RoomMatcher.TryPick(_requests[i],options,out room,_invited);
                var guest=(GuestSegment)i;
                int paid=fallback;
                for (int k=0; k<options.Count; ++k)
                {
                    if (options[k].roomNumber!=room) continue;
                    options.RemoveAt(k);
                    if (_sim.Furniture.RequiredFurnitureWorking(room))
                    {
                        float priceRatio=fixedRoom>0 ? _ratio*fallback/_sim.Special.listed : _ratio;
                        var stay=_sim.ArrivalStay(room,null,guest,priceRatio,wait,fixedRoom>0 ? fallback : 0);
                        paid=_sim.PriceNight(stay,room,false,0).paid;
                    }
                    break;
                }
                expected += paid*_mix.WeightOf(guest);
            }
            return expected;
        }
    }
}
