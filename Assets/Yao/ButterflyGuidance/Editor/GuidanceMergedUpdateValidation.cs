using System;
using System.Reflection;
using ButterflyEffect.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ButterflyEffect.Guidance.Editor
{
    public static class GuidanceMergedUpdateValidation
    {
        [MenuItem("Tools/Butterfly Effect/Validate Merged Update")]
        public static void Validate()
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Exit Play mode before checking merged updates.");
            Scene previous = SceneManager.GetActiveScene();
            Scene temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                CheckFrozenEndingState(temporary);
                CheckHeldBucketButtonPriority(temporary);
                Debug.Log("Merged update checks passed: eight ending combinations, frozen results across portal and narration, "
                    + "live campsite choices, cleared results, and desktop button use while carrying a bucket.");
            }
            finally
            {
                EditorSceneManager.CloseScene(temporary, true);
                if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            }
        }

        private static void CheckFrozenEndingState(Scene scene)
        {
            var root = new GameObject("Merged ending results");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.SetActive(false);
            var previous = PrototypeSession.Instance;
            try
            {
                var session = root.AddComponent<PrototypeSession>();
                SetSession(session);
                var portal = root.AddComponent<GuidanceReturnPortal>();
                var ending = Bridge(root, "Ending narration", session, GuidanceSceneRole.CampusEnding);
                var campsite = Bridge(root, "Live campsite", session, GuidanceSceneRole.Campsite);
                string[] expected = { "5_CampusEnd_Main", "2_CampusFire_Main", "2_CampusFire_Main", "3_CampusFire_Main",
                    "2_CampusFire_Main", "3_CampusFire_Main", "3_CampusFire_Main", "4_CampusFire_Main" };
                for (int mask = 0; mask < expected.Length; mask++)
                {
                    session.ClearFinalResults();
                    session.state = State(mask);
                    Require(portal.ResolveEndingScene() == expected[mask],
                        "The uncaptured ending was wrong for station combination " + mask + ".");
                    session.CaptureFinalResults();
                    session.state = State(mask ^ 7);
                    Require(portal.ResolveEndingScene() == expected[mask],
                        "Scene teardown changed the captured return destination for station combination " + mask + ".");
                    ending.SyncFromSession();
                    campsite.SyncFromSession();
                    CheckDirector(ending.director, mask, "Captured ending narration");
                    CheckDirector(campsite.director, mask ^ 7, "Live campsite narration");
                    session.ClearFinalResults();
                    Require(ReferenceEquals(session.ResultState, session.state)
                        && portal.ResolveEndingScene() == expected[mask ^ 7],
                        "Clearing a captured result did not restore the current physical ending.");
                    ending.SyncFromSession();
                    CheckDirector(ending.director, mask ^ 7, "Cleared ending narration");
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                SetSession(previous);
            }
        }

        private static void CheckHeldBucketButtonPriority(Scene scene)
        {
            var root = new GameObject("Desktop bucket button regression");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.SetActive(false);
            var previous = PrototypeSession.Instance;
            var previousGrab = PrototypeInteractionPolicy.GrabHandler;
            var previousUse = PrototypeInteractionPolicy.UseHandler;
            var previousPress = PrototypeInteractionPolicy.PressHandler;
            try
            {
                var session = root.AddComponent<PrototypeSession>();
                SetSession(session);
                var playerObject = new GameObject("Desktop player");
                playerObject.transform.SetParent(root.transform, false);
                var player = playerObject.AddComponent<DesktopPlayer>();
                var cameraObject = new GameObject("Player camera");
                cameraObject.transform.SetParent(playerObject.transform, false);
                player.view = cameraObject.AddComponent<Camera>();
                var bucketObject = new GameObject("Held bucket");
                bucketObject.transform.SetParent(root.transform, false);
                var bucket = bucketObject.AddComponent<WaterBucketItem>();
                Invoke(bucket, "Awake");
                bucket.refillPoint = bucket.transform;
                bucket.waterLeft = 0f;
                var buttonObject = new GameObject("Fireworks button");
                buttonObject.transform.SetParent(root.transform, false);
                var button = buttonObject.AddComponent<PrototypeButton>();
                int pressed = 0;
                button.onPressed.AddListener(() => pressed++);
                PrototypeInteractionPolicy.GrabHandler = item => item == bucket;
                PrototypeInteractionPolicy.UseHandler = item => item == bucket;
                PrototypeInteractionPolicy.PressHandler = item => item == button;
                root.SetActive(true);
                player.Grab(bucket);
                Require(player.Held == bucket && bucket.IsHeld, "The desktop bucket fixture could not acquire its item.");
                typeof(DesktopPlayer).GetField("targetButton", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, button);
                player.UseTarget();
                Require(pressed == 1 && bucket.waterLeft == 0f && session.state.bucketRefills == 0,
                    "A carried bucket stole F from an available physical button.");
                PrototypeInteractionPolicy.PressHandler = _ => false;
                player.UseTarget();
                Require(pressed == 1 && bucket.waterLeft == bucket.capacity && session.state.bucketRefills == 1,
                    "A blocked button prevented the held bucket's normal refill action.");
            }
            finally
            {
                Object.DestroyImmediate(root);
                SetSession(previous);
                PrototypeInteractionPolicy.GrabHandler = previousGrab;
                PrototypeInteractionPolicy.UseHandler = previousUse;
                PrototypeInteractionPolicy.PressHandler = previousPress;
            }
        }

        private static GuidanceSceneBridge Bridge(GameObject root, string name, PrototypeSession session, GuidanceSceneRole role)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            var bridge = child.AddComponent<GuidanceSceneBridge>();
            bridge.session = session;
            bridge.role = role;
            bridge.director = child.AddComponent<GuidanceDirector>();
            return bridge;
        }

        private static ChoiceState State(int mask) => new ChoiceState
        {
            cigarette = (mask & 1) == 0 ? CigaretteCondition.Disposed : CigaretteCondition.Dropped,
            campfire = (mask & 2) == 0 ? FireCondition.Cold : FireCondition.Burning,
            fireworksEverLaunched = (mask & 4) != 0
        };

        private static void CheckDirector(GuidanceDirector director, int mask, string context)
        {
            Require(director.State.Cigarette == ((mask & 1) == 0 ? CigaretteStatus.Disposed : CigaretteStatus.Ground)
                && director.State.Campfire == ((mask & 2) == 0 ? CampfireStatus.Cold : CampfireStatus.Burning)
                && director.State.FireworksIgnited == ((mask & 4) != 0),
                context + " read the wrong side of the captured/live state boundary.");
        }

        private static void SetSession(PrototypeSession value) => typeof(PrototypeSession)
            .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).SetValue(null, value);
        private static void Invoke(object target, string method) => target.GetType()
            .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        private static void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); }
    }
}
