using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace ButterflyEffect.Prototype
{
    [DefaultExecutionOrder(-500)]
    public sealed class PrototypeSession : MonoBehaviour
    {
        public EndingRule endingRule = EndingRule.CampsiteFinal;
        public ChoiceState state = new ChoiceState();
        public UnityEvent onStateChanged = new UnityEvent();
        public bool showDebrief;
        public string message = "";
        public static PrototypeSession Instance { get; private set; }

        public bool hasFinalResult;
        public int finalMissedChoices;
        public int finalActions;
        public int finalMarshmallows;
        public int finalFireworks;
        [SerializeField] private ChoiceState finalState;

        // Scene teardown can release held props. The ending uses the state captured
        // before loading, so those automatic changes cannot rewrite the result.
        public ChoiceState ResultState => hasFinalResult && finalState != null ? finalState : state;
        public int MissedChoices => hasFinalResult ? finalMissedChoices : state.UnsafeStations(endingRule);
        public int CorrectChoices => 3 - MissedChoices;
        public int ActionsPerformed => hasFinalResult ? finalActions : state.totalActions;

        public void CaptureFinalResults()
        {
            if (hasFinalResult) return;
            finalState = state.Copy();
            finalMissedChoices = finalState.UnsafeStations(EndingRule.CampsiteFinal);
            finalActions = finalState.totalActions;
            finalMarshmallows = finalState.marshmallowsEaten;
            finalFireworks = finalState.fireworksLaunched;
            hasFinalResult = true;
            Changed();
        }

        public void ClearFinalResults()
        {
            hasFinalResult = false;
            finalState = null;
            finalMissedChoices = 0;
            finalActions = 0;
            finalMarshmallows = 0;
            finalFireworks = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearInstance() { Instance = null; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == "Campus_Start" || scene.name == "0_CampusStart_Main" || scene.name == "1_Campsite_Main")
            {
                state = new ChoiceState();
                showDebrief = false;
                message = "";
                ClearFinalResults();
            }
            if (scene.name == "1_Campsite_Main") endingRule = EndingRule.CampsiteFinal;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance == this) Instance = null;
        }

        public void Changed() { onStateChanged.Invoke(); }
        public void Say(string text) { message = text; Changed(); }
        public void ShowDebrief() { showDebrief = !showDebrief; }

        [ContextMenu("Print Current Results")]
        public void PrintCurrentResults()
        {
            Debug.Log($"Safe choices: {CorrectChoices}/3 | Errors: {MissedChoices}/3 | Actions: {ActionsPerformed}", this);
        }

        public void ResetRun()
        {
            DesktopPlayer player = FindFirstObjectByType<DesktopPlayer>();
            if (player != null) player.DropHeld(false);
            ClearFinalResults();
            state = new ChoiceState();
            showDebrief = false;
            message = "";
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MonoBehaviour behaviour in behaviours)
                if (behaviour is IPrototypeResettable resettable) resettable.ResetPrototype();
            if (player != null) player.ResetToStation(0);
            foreach (MonoBehaviour behaviour in behaviours)
                if (behaviour.isActiveAndEnabled && behaviour is IPrototypeRunResetListener listener) listener.OnPrototypeRunReset();
            if (player != null)
            {
                player.GrabStartingCigarette();
                // Equipping the starting item is setup, not a player action.
                state.itemsPickedUp = 0;
                state.totalActions = 0;
            }
            Changed();
        }
    }
}
