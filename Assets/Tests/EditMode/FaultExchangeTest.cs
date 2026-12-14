using NUnit.Framework;

namespace OldTownHotel.Tests.EditMode
{
    public class FaultExchangeTest
    {
        private static HotelSim Create(int cash, out FurnitureInstance bed)
        {
            var s = new HotelSim(new RoomLedger(new[] {
                new RoomDefinition(201,1,1,Room2DRoomCategory.Single,RoomTier.Old,RoomSimState.Blocked) }),
                new StaffRoster(),RoomRateTable.Default,DemandConfig.Default,cash,89);
            bed = s.Furniture.Place(201,FurnitureCatalog.SaggingBed,.1f,.05f,2,3,4);
            bed.faultLineIndex = 0;
            s.Furniture.Place(201,FurnitureCatalog.BasicBathroom);
            return s;
        }

        [Test]
        public void TradeInPreservesPlacedDesignAndOnlyReopensForCleaning()
        {
            var s = Create(294,out var bed);
            int anchor = bed.anchorId;
            bed.patchedUp = true;
            Assert.That(s.QuoteFaultExchange(201,bed.instanceId,out var quote));
            Assert.That(quote.reopens);
            Assert.That(quote.credit,Is.EqualTo(6));
            Assert.That(quote.Due,Is.EqualTo(294));
            Assert.That(s.TryExchangeFault(quote));
            Assert.That(s.Cash,Is.Zero);
            Assert.That(s.Rooms.At(201).state,Is.EqualTo(RoomSimState.Dirty));
            Assert.That(s.Journey.State.renovated,Is.Empty);
            Assert.That(!bed.IsFaulted && !bed.patchedUp && !bed.taped);
            Assert.That(bed.health == 1 && bed.newness == 1 && bed.visualVariantId == 4);
            Assert.That(bed.anchorId == anchor && bed.posX == 2 && bed.posY == 3);
            Assert.That(!s.TryExchangeFault(quote));
        }

        [Test]
        public void StaleOffersAndOccupiedRoomsNeverCharge()
        {
            var s = Create(800,out var bed);
            Assert.That(s.QuoteFaultExchange(201,bed.instanceId,out var q));
            bed.wrecked = true;
            Assert.That(!s.TryExchangeFault(q));
            Assert.That(s.QuoteFaultExchange(201,bed.instanceId,out var wrecked));
            Assert.That(wrecked.Due,Is.EqualTo(300));
            s.Rooms.SetState(201,RoomSimState.Occupied);
            Assert.That(!s.TryExchangeFault(wrecked));
            s.Rooms.SetState(201,RoomSimState.Blocked);
            bed.repairDaysRemaining = 1;
            Assert.That(!s.TryExchangeFault(wrecked));
            Assert.That(s.Cash,Is.EqualTo(800));
        }

        [Test]
        public void OutstandingFaultStillBlocksSalesAndNoCreditIsCreated()
        {
            var s = Create(301,out var bed);
            var bath = s.Furniture.InRoom(201)[1];
            bath.faultLineIndex = 0;
            Assert.That(s.QuoteFaultExchange(201,bed.instanceId,out var q));
            Assert.That(!q.reopens);
            bath.faultLineIndex = -1;
            Assert.That(!s.TryExchangeFault(q));
            bath.faultLineIndex = 0;
            Assert.That(s.TryExchangeFault(q));
            Assert.That(s.Rooms.At(201).state,Is.EqualTo(RoomSimState.Blocked));
            Assert.That(s.QuoteFaultExchange(201,bath.instanceId,out q));
            Assert.That(!s.TryExchangeFault(q));
            Assert.That(s.Cash,Is.EqualTo(7));
            Assert.That(bath.IsFaulted);
        }
    }
}
