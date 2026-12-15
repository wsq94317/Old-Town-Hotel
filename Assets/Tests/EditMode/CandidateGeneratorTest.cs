using NUnit.Framework;
using UnityEngine;

namespace OldTownHotel.Tests.EditMode
{
    [TestFixture]
    public class CandidateGeneratorTest
    {
        private StaffArchetypeSO _arch;

        [SetUp]
        public void SetUp()
        {
            _arch = ScriptableObject.CreateInstance<StaffArchetypeSO>();
            _arch.role = StaffRole.Housekeeper;
            _arch.namePool = new[] { "Bob", "Liz", "Ann" };
            _arch.wageMin = 30; _arch.wageMax = 60;
            _arch.speedRange = new Vector2Int(40, 80);
            _arch.qualityRange = new Vector2Int(20, 70);
            _arch.staminaRange = new Vector2Int(50, 90);
            _arch.educationLevel = 1;
            _arch.possibleTraits = new[] { StaffTrait.Clumsy, StaffTrait.Cheap, StaffTrait.FastHands };
            _arch.minTraits = 1; _arch.maxTraits = 2;
        }

        [TearDown]
        public void TearDown() { if (_arch != null) Object.DestroyImmediate(_arch); }

        [Test]
        public void Generate_SameSeed_IsDeterministic()
        {
            var a = CandidateGenerator.Generate(_arch, 42);
            var b = CandidateGenerator.Generate(_arch, 42);
            Assert.That(b.Role, Is.EqualTo(a.Role));
            Assert.That(b.DisplayName, Is.EqualTo(a.DisplayName));
            Assert.That(b.DailyWage, Is.EqualTo(a.DailyWage));
            Assert.That(b.Attributes.Speed, Is.EqualTo(a.Attributes.Speed));
            Assert.That(b.Attributes.Quality, Is.EqualTo(a.Attributes.Quality));
            Assert.That(b.Attributes.Stamina, Is.EqualTo(a.Attributes.Stamina));
            Assert.That(b.Traits, Is.EqualTo(a.Traits));
        }

        [Test]
        public void Generate_RespectsWageAndAttributeRanges()
        {
            for (int seed = 1; seed <= 25; seed++)
            {
                var c = CandidateGenerator.Generate(_arch, seed);
                Assert.That(c.Role, Is.EqualTo(StaffRole.Housekeeper));
                Assert.That(c.DailyWage, Is.InRange(30, 60));
                Assert.That(c.Attributes.Speed, Is.InRange(40, 80));
                Assert.That(c.Attributes.Quality, Is.InRange(20, 70));
                Assert.That(c.Attributes.Stamina, Is.InRange(50, 90));
                Assert.That(c.Traits.Count, Is.InRange(1, 2));
                Assert.That(c.EducationLevel, Is.EqualTo(1));
            }
        }

        [Test]
        public void GeneratePool_ReturnsRequestedCount()
        {
            var pool = CandidateGenerator.GeneratePool(new[] { _arch }, 3, 7);
            Assert.That(pool.Count, Is.EqualTo(3));
        }

        [Test]
        public void DailyBoard_AlwaysOffersReceptionAndPreservesTheFirstThreeRolls()
        {
            var reception = ScriptableObject.CreateInstance<StaffArchetypeSO>();
            try
            {
                reception.role = StaffRole.Reception;
                reception.wageMin = 40;
                reception.wageMax = 75;
                var pool = new[] { _arch, reception };
                bool sawExtra = false;
                for (int day = 1; day <= 30; day++)
                {
                    var first = CandidateGenerator.GeneratePool(pool, 3, 1000 + day);
                    var board = CandidateGenerator.GenerateDailyBoard(pool, day);
                    for (int i = 0; i < first.Count; i++)
                    {
                        Assert.That(board[i].Role, Is.EqualTo(first[i].Role));
                        Assert.That(board[i].DailyWage, Is.EqualTo(first[i].DailyWage));
                    }
                    Assert.That(board.Exists(c => c.Role == StaffRole.Reception), Is.True);
                    bool fallback = !first.Exists(c => c.Role == StaffRole.Reception);
                    Assert.That(board.Count, Is.EqualTo(fallback ? 4 : 3));
                    if (fallback)
                    {
                        sawExtra = true;
                        Assert.That(board[3].DailyWage, Is.EqualTo(CandidateGenerator.GenerateDailyBoard(pool, day)[3].DailyWage));
                    }
                }
                Assert.That(sawExtra, Is.True);
            }
            finally { Object.DestroyImmediate(reception); }
        }

        [Test]
        public void Townhouse_AddsOneMissingKeeperAfterOriginalSlotsIncludingExtraReception()
        {
            var reception = Object.Instantiate(_arch);
            var inspector = Object.Instantiate(_arch);
            try
            {
                reception.role = StaffRole.Reception;
                inspector.role = StaffRole.Inspector;
                var pool = new[] { inspector, reception, _arch };
                bool five = false;
                void Same(StaffMember original, StaffMember actual)
                {
                    Assert.That(actual.Role, Is.EqualTo(original.Role));
                    Assert.That(actual.DisplayName, Is.EqualTo(original.DisplayName));
                    Assert.That(actual.DailyWage, Is.EqualTo(original.DailyWage));
                    Assert.That(actual.Attributes.Speed, Is.EqualTo(original.Attributes.Speed));
                    Assert.That(actual.Traits, Is.EqualTo(original.Traits));
                }
                for (int day = 1; day <= 120; day++)
                {
                    var original = CandidateGenerator.GenerateDailyBoard(pool,day);
                    var small = CandidateGenerator.GenerateDailyBoard(pool,day,HotelScale.LaneInn);
                    Assert.That(small.Count,Is.EqualTo(original.Count));
                    bool needsKeeper = !original.Exists(x => x.Role == StaffRole.Housekeeper);
                    for (var scale = HotelScale.Townhouse; scale <= HotelScale.Grand; scale++)
                    {
                        var board = CandidateGenerator.GenerateDailyBoard(pool,day,scale);
                        Assert.That(board.Count,Is.EqualTo(small.Count + (needsKeeper ? 1 : 0)));
                        for (int i = 0; i < small.Count; i++)
                        {
                            Same(original[i],small[i]);
                            Same(original[i],board[i]);
                        }
                        five |= board.Count == 5;
                        if (needsKeeper) Same(CandidateGenerator.Generate(_arch,day+3000),board[small.Count]);
                    }
                }
                Assert.That(five);
                Assert.That(CandidateGenerator.GenerateDailyBoard(new[] { reception },3,HotelScale.Grand).Count,Is.EqualTo(3));
                Assert.That(CandidateGenerator.GenerateDailyBoard(null,3,HotelScale.Townhouse),Is.Empty);
            }
            finally { Object.DestroyImmediate(reception); Object.DestroyImmediate(inspector); }
        }

        [Test]
        public void GeneratePool_EmptyOrZero_ReturnsEmpty()
        {
            Assert.That(CandidateGenerator.GeneratePool(new StaffArchetypeSO[0], 3, 1).Count, Is.EqualTo(0));
            Assert.That(CandidateGenerator.GeneratePool(new[] { _arch }, 0, 1).Count, Is.EqualTo(0));
        }
    }
}
