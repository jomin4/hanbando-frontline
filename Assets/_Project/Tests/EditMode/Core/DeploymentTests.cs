using System;
using System.Collections.Generic;
using NUnit.Framework;
using Frontline.Core;

namespace Frontline.Tests.EditMode
{
    public class DeploymentTests
    {
        // MiniFront 청군: 0,1 보병 / 2 기갑 / 3 포병 (4부대), 사령부 0, 인접 1·2
        private static GameState Create()
            => GameState.CreateInitial(TestScenario.Create(TestMaps.MiniFront()));

        private static Dictionary<int, int> P(params (int unit, int region)[] items)
        {
            var d = new Dictionary<int, int>();
            foreach (var (u, r) in items) d[u] = r;
            return d;
        }

        [Test]
        public void Validate_OwnRegion_Ok()
        {
            var s = Create();
            Assert.That(Deployment.Validate(s, Faction.Blue, P((0, 0), (1, 1))), Is.Empty);
        }

        [Test]
        public void Validate_EnemyRegion()
        {
            var s = Create();
            var issues = Deployment.Validate(s, Faction.Blue, P((0, 6)));
            Assert.That(issues.Count, Is.EqualTo(1));
            Assert.That(issues[0].UnitId, Is.EqualTo(0));
            Assert.That(issues[0].Error, Is.EqualTo(DeploymentError.RegionNotOwned));
        }

        [Test]
        public void Validate_FourInOneRegion()
        {
            var s = Create();
            var issues = Deployment.Validate(s, Faction.Blue, P((0, 0), (1, 0), (2, 0), (3, 0)));
            Assert.That(issues.Count, Is.EqualTo(1));
            Assert.That(issues[0].UnitId, Is.EqualTo(3));
            Assert.That(issues[0].Error, Is.EqualTo(DeploymentError.StackLimit));
        }

        [Test]
        public void Validate_CountsAlreadyPlacedUnits_ButNotMovedOnes()
        {
            var s = Create();
            TestState.Place(s, 0, 0); TestState.Place(s, 1, 0); TestState.Place(s, 2, 0);
            Assert.That(Deployment.Validate(s, Faction.Blue, P((3, 0)))[0].Error,
                Is.EqualTo(DeploymentError.StackLimit));
            // 유닛 0을 옮기면서 3을 넣으면 가능
            Assert.That(Deployment.Validate(s, Faction.Blue, P((0, 1), (3, 0))), Is.Empty);
            // 이미 있는 자리에 다시 배치해도 한도 안
            Assert.That(Deployment.Validate(s, Faction.Blue, P((0, 0))), Is.Empty);
        }

        [Test]
        public void Validate_EnemyUnit()
        {
            var s = Create();
            var issues = Deployment.Validate(s, Faction.Blue, P((4, 0)));
            Assert.That(issues[0].Error, Is.EqualTo(DeploymentError.NotOwnUnit));
        }

        [Test]
        public void Validate_UnknownUnit()
        {
            var s = Create();
            Assert.That(Deployment.Validate(s, Faction.Blue, P((99, 0)))[0].Error,
                Is.EqualTo(DeploymentError.UnknownUnit));
        }

        [Test]
        public void Validate_BadRegion()
        {
            var s = Create();
            Assert.That(Deployment.Validate(s, Faction.Blue, P((0, 99)))[0].Error,
                Is.EqualTo(DeploymentError.UnknownRegion));
            Assert.That(Deployment.Validate(s, Faction.Blue, P((0, -1)))[0].Error,
                Is.EqualTo(DeploymentError.UnknownRegion));
        }

        [Test]
        public void Apply_Valid_PlacesUnits()
        {
            var s = Create();
            Deployment.Apply(s, Faction.Blue, P((0, 1), (1, 2)));
            Assert.That(s.Unit(0).Region, Is.EqualTo(1));
            Assert.That(s.Unit(1).Region, Is.EqualTo(2));
        }

        [Test]
        public void Apply_Invalid_Throws()
        {
            var s = Create();
            Assert.Throws<InvalidOperationException>(() => Deployment.Apply(s, Faction.Blue, P((0, 6))));
            Assert.That(s.Unit(0).Region, Is.EqualTo(-1));
        }

        [Test]
        public void AutoDeploy_FillsHqThenNeighbors()
        {
            var s = Create();
            Deployment.AutoDeployRemaining(s, Faction.Blue);
            Assert.That(s.Unit(0).Region, Is.EqualTo(0));
            Assert.That(s.Unit(1).Region, Is.EqualTo(0));
            Assert.That(s.Unit(2).Region, Is.EqualTo(0));
            Assert.That(s.Unit(3).Region, Is.EqualTo(1));
        }

        [Test]
        public void AutoDeploy_KeepsManualPlacements()
        {
            var s = Create();
            TestState.Place(s, 0, 4);
            Deployment.AutoDeployRemaining(s, Faction.Blue);
            Assert.That(s.Unit(0).Region, Is.EqualTo(4));
            Assert.That(s.Unit(1).Region, Is.EqualTo(0));
            Assert.That(s.Unit(2).Region, Is.EqualTo(0));
            Assert.That(s.Unit(3).Region, Is.EqualTo(0));
        }

        [Test]
        public void AutoDeploy_DoesNotTouchEnemy()
        {
            var s = Create();
            Deployment.AutoDeployRemaining(s, Faction.Blue);
            Assert.That(s.Unit(4).Region, Is.EqualTo(-1));
        }
    }
}
