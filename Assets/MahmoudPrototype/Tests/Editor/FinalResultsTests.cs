using NUnit.Framework;
using UnityEngine;

namespace ButterflyEffect.Prototype.Tests
{
    public sealed class FinalResultsTests
    {
        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(4, 1)]
        [TestCase(5, 2)]
        [TestCase(6, 2)]
        [TestCase(7, 3)]
        public void FinalScoringCoversEveryStationCombination(int unsafeMask, int expectedErrors)
        {
            var state = new ChoiceState
            {
                cigarette = (unsafeMask & 1) == 0 ? CigaretteCondition.Disposed : CigaretteCondition.Dropped,
                campfire = (unsafeMask & 2) == 0 ? FireCondition.Cold : FireCondition.Burning,
                fireworksEverLaunched = (unsafeMask & 4) != 0
            };
            Assert.That(state.UnsafeStations(EndingRule.CampsiteFinal), Is.EqualTo(expectedErrors));
            Assert.That((int)state.PreviewEnding(EndingRule.CampsiteFinal), Is.EqualTo(expectedErrors));
        }

        [Test]
        public void CapturedResultsSurviveSceneTeardownAndRepeatedCapture()
        {
            // Keep this object inactive: the snapshot test does not install a global
            // session or disturb a scene that is open in the editor.
            var root = new GameObject("Final result regression");
            root.SetActive(false);
            try
            {
                var session = root.AddComponent<PrototypeSession>();
                session.state = new ChoiceState
                {
                    cigarette = CigaretteCondition.Disposed,
                    campfire = FireCondition.Cold,
                    totalActions = 17,
                    marshmallowsEaten = 2,
                    fireworksLaunched = 0
                };
                session.CaptureFinalResults();
                session.state.RecordCigarette(CigaretteCondition.Dropped, true);
                session.state.RecordCampfire(FireCondition.Burning);
                session.state.RecordFirework();
                session.state.marshmallowsEaten++;
                session.CaptureFinalResults();

                Assert.That(session.CorrectChoices, Is.EqualTo(3));
                Assert.That(session.ActionsPerformed, Is.EqualTo(17));
                Assert.That(session.finalMarshmallows, Is.EqualTo(2));
                Assert.That(session.finalFireworks, Is.Zero);
                Assert.That(session.ResultState.cigarette, Is.EqualTo(CigaretteCondition.Disposed));
                Assert.That(session.ResultState.campfire, Is.EqualTo(FireCondition.Cold));
                Assert.That(session.ResultState.fireworksEverLaunched, Is.False);

                session.ClearFinalResults();
                Assert.That(session.hasFinalResult, Is.False);
                Assert.That(session.CorrectChoices, Is.Zero);
                Assert.That(session.ActionsPerformed, Is.EqualTo(18));
                Assert.That(session.ResultState, Is.SameAs(session.state));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
