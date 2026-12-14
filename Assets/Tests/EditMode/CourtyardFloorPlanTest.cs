#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CourtyardFloorPlanTest
{
    [TestCase(2)] [TestCase(3)]
    public void EachGuestEntersAndLeavesViaTheirOwnDoorAndThePublicCorridors(int floor)
    {
        var route = new GuestFloorRoute();
        var lift = new Vector3(7.6f, FloorMath.BaseYFor(floor - 1), 0);
        for (int i = 1; i <= 50; ++i)
        {
            int number = floor * 100 + i;
            var room = HotelFloorPlan.Room(number);
            route.Build(lift, room.Centre);
            Assert.That(route.CardStop, Is.GreaterThan(0), number.ToString());
            Assert.That(route.Points[route.CardStop], Is.EqualTo(room.Door - room.Outward * .55f));
            Assert.That(route.Points[route.Points.Count - 1], Is.EqualTo(room.Centre));
            AssertPublicAccess(route, lift, room, number);

            route.Build(room.Centre, lift);
            Assert.That(route.CardStop, Is.EqualTo(-1));
            Assert.That(route.Points[0], Is.EqualTo(room.Door + room.Outward));
            Assert.That(route.Points[route.Points.Count - 1], Is.EqualTo(lift));
            AssertPublicAccess(route, room.Centre, room, number);
        }
    }

    private static void AssertPublicAccess(GuestFloorRoute route, Vector3 start, HotelFloorPlan.RoomPose room, int number)
    {
        bool onRunner = false;
        foreach (var point in route.Points)
        {
            if (Mathf.Abs(point.z) == HotelFloorPlan.WingCorridorZ) onRunner = true;
            int steps = Mathf.CeilToInt(Vector3.Distance(start, point) / .1f);
            for (int j = 1; j <= steps; ++j)
            {
                Vector3 p = Vector3.Lerp(start, point, (float)j / steps);
                if (HotelFloorPlan.InCourtyard(p)) Assert.Fail(number + " crosses a light well at " + p);
                if (Mathf.Abs(p.x) <= 10f || Mathf.Abs(p.x) >= 40f ||
                    Mathf.Abs(Mathf.Abs(p.z) - HotelFloorPlan.WingCorridorZ) <= 1.5f) continue;
                if (Mathf.Abs(p.x - room.Centre.x) > 2.5f || Mathf.Abs(p.z - room.Centre.z) > 2.5f)
                    Assert.Fail(number + " crosses a different room at " + p);
            }
            start = point;
        }
        Assert.That(onRunner, Is.True, number.ToString());
    }

    [Test]
    public void RetargetingInTheWestWingDoesNotCutDiagonallyThrough201()
    {
        var route = new GuestFloorRoute();
        var lift = new Vector3(9.3f, 4, 0);
        route.Build(lift, HotelFloorPlan.Room(209).Centre);
        route.Build(new Vector3(-21, 4.05f, 12.25f), lift);
        Assert.That(route.CardStop, Is.EqualTo(-1));
        Assert.That(route.Points[0].z, Is.EqualTo(12f));
        Assert.That(route.Points[1].x, Is.InRange(-9f, 9f));
        Assert.That(route.Points[1].z, Is.EqualTo(12f));

        var desk = new Vector3(.9f, 0, 2.2f);
        route.Build(HotelFloorPlan.Entrance, desk);
        CollectionAssert.AreEqual(new[] { desk }, route.Points, "Lobby travel must not inherit a room route.");
    }

    [TestCase(2)] [TestCase(3)]
    public void FiftyRoomsFitTheBuildingWithoutOverlappingEachOtherOrTheLightWells(int floor)
    {
        var centres=new List<Vector3>();var wings=new int[5];
        for(int i=1;i<=50;i++){
            var pose=HotelFloorPlan.Room(floor*100+i);wings[pose.Wing]++;
            Assert.That(Mathf.Abs(pose.Centre.x)+2.5f,Is.LessThan(HotelFloorPlan.Width*.5f));
            Assert.That(Mathf.Abs(pose.Centre.z)+2.5f,Is.LessThan(HotelFloorPlan.Depth*.5f));
            Assert.That(Vector3.Distance(pose.Centre,pose.Door),Is.EqualTo(2.5f).Within(.001f));
            foreach(int x in new[]{-1,1})foreach(int z in new[]{-1,1})
                Assert.That(HotelFloorPlan.InCourtyard(pose.Centre+new Vector3(x*2.49f,0,z*2.49f)),Is.False,"Room "+i);
            foreach(var prior in centres)Assert.That(Mathf.Abs(prior.x-pose.Centre.x)<4.99f&&Mathf.Abs(prior.z-pose.Centre.z)<4.99f,Is.False,"Room "+i+" overlaps another room.");
            centres.Add(pose.Centre);
        }
        CollectionAssert.AreEqual(new[]{12,12,12,12,2},wings);
    }
    [Test]
    public void ConsecutiveRoomNumbersFaceEachOtherAcrossTheSameShortCorridor()
    {
        for(int n=1;n<=48;n+=2){
            var a=HotelFloorPlan.Room(200+n);var b=HotelFloorPlan.Room(201+n);
            Assert.That(a.Centre.x,Is.EqualTo(b.Centre.x));Assert.That(a.Outward,Is.EqualTo(-b.Outward));
            Assert.That(Vector3.Distance(a.Door,b.Door),Is.EqualTo(3).Within(.001f));
        }
    }
    [Test]
    public void StructuralGridAndRoomStacksMatchOnBothGuestFloors()
    {
        for(int n=1;n<=50;n++){
            var lower=HotelFloorPlan.Room(200+n);var upper=HotelFloorPlan.Room(300+n);
            Assert.That(upper.Centre-lower.Centre,Is.EqualTo(Vector3.up*4));
            Assert.That(upper.Outward,Is.EqualTo(lower.Outward));
        }
        Assert.That(HotelFloorPlan.Width/HotelFloorPlan.Depth,Is.LessThan(2.2f));
    }
    [Test]
    public void OldWestWingCameraAndManagerPositionsMigrateToTheSameNumberedRoom()
    {
        var target=HotelFloorPlan.MigrateLegacyPoint(new Vector3(-112.5f,4,-4));
        var pose=HotelFloorPlan.Room(250);
        Assert.That(target,Is.EqualTo(pose.Door-pose.Outward));
        Assert.That(HotelFloorPlan.InCourtyard(target),Is.False);
    }
    [Test]
    public void GuestPlanMatchesThePortraitOverviewAcrossAllWings()
    {
        var yaw = HotelCameraFraming.OverviewYaw(new Rect(0, 0, 400, 640));
        var camera = Quaternion.Euler(HotelCameraFraming.OverviewPitch, yaw, 0);
        for (int i = 201; i <= 250; ++i)
        {
            var p = HotelFloorPlan.Room(i).Centre;
            var plan = HotelFloorPlan.MapPoint(p);
            p.y = 0;
            var screen = Quaternion.Inverse(camera) * p;
            float pitch = HotelCameraFraming.OverviewPitch * Mathf.Deg2Rad;
            Assert.That((plan.x - .5f) * HotelFloorPlan.Depth, Is.EqualTo(screen.x).Within(.0001f), i.ToString());
            Assert.That((plan.y - .5f) * HotelFloorPlan.Width * Mathf.Sin(pitch), Is.EqualTo(screen.y).Within(.0001f), i.ToString());
        }
    }

    [Test]
    public void SpatialMapKeepsEveryRoomTargetInsideThePlan()
    {
        for(int i=1;i<=50;i++){
            var p=HotelFloorPlan.MapPoint(HotelFloorPlan.Room(200+i).Centre);
            Assert.That(p.x,Is.InRange(.065f,.935f));Assert.That(p.y,Is.InRange(.029f,.971f));
        }
    }
}

#endif
