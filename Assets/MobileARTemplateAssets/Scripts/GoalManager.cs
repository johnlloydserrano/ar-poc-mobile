using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UnityEngine.XR.Templates.AR
{
    /// <summary>
    /// Data structure to save spawned object information
    /// </summary>
    [System.Serializable]
    public class SpawnedObjectData
    {
        public int prefabIndex;
        public float posX, posY, posZ;
        public float rotX, rotY, rotZ, rotW;
    }

    /// <summary>
    /// Wrapper class for JSON serialization
    /// </summary>
    [System.Serializable]
    public class SpawnedObjectsWrapper
    {
        public List<SpawnedObjectData> objects = new List<SpawnedObjectData>();
    }

    /// <summary>
    /// Onboarding goal to be achieved as part of the <see cref="GoalManager"/>.
    /// </summary>
    public struct Goal
    {
        /// <summary>
        /// Goal state this goal represents.
        /// </summary>
        public GoalManager.OnboardingGoals CurrentGoal;

        /// <summary>
        /// This denotes whether a goal has been completed.
        /// </summary>
        public bool Completed;

        /// <summary>
        /// Creates a new Goal with the specified <see cref="GoalManager.OnboardingGoals"/>.
        /// </summary>
        /// <param name="goal">The <see cref="GoalManager.OnboardingGoals"/> state to assign to this Goal.</param>
        public Goal(GoalManager.OnboardingGoals goal)
        {
            CurrentGoal = goal;
            Completed = false;
        }
    }

    /// <summary>
    /// The GoalManager cycles through a list of Goals, each representing
    /// an <see cref="GoalManager.OnboardingGoals"/> state to be completed by the user.
    /// </summary>
    public class GoalManager : MonoBehaviour
    {
        /// <summary>
        /// State representation for the onboarding goals for the GoalManager.
        /// </summary>
        public enum OnboardingGoals
        {
            /// <summary>
            /// Current empty scene
            /// </summary>
            Empty,

            /// <summary>
            /// Find/scan for AR surfaces
            /// </summary>
            FindSurfaces,

            /// <summary>
            /// Tap a surface to spawn an object
            /// </summary>
            TapSurface,

            /// <summary>
            /// Show movement hints
            /// </summary>
            Hints,

            /// <summary>
            /// Show scale and rotate hints
            /// </summary>
            Scale,

            /// <summary>
            /// Reposition an existing object
            /// </summary>
            RepositionObject
        }

        /// <summary>
        /// Individual step instructions to show as part of a goal.
        /// </summary>
        [Serializable]
        public class Step
        {
            /// <summary>
            /// The GameObject to enable and show the user in order to complete the goal.
            /// </summary>
            [SerializeField]
            public GameObject stepObject;

            /// <summary>
            /// The text to display on the button shown in the step instructions.
            /// </summary>
            [SerializeField]
            public string buttonText;

            /// <summary>
            /// This indicates whether to show an additional button to skip the current goal/step.
            /// </summary>
            [SerializeField]
            public bool includeSkipButton;

            // Store original text for strikethrough
            [HideInInspector]
            public string originalText;
        }

        [Tooltip("List of Goals/Steps to complete as part of the user onboarding.")]
        [SerializeField]
        List<Step> m_StepList = new List<Step>();

        /// <summary>
        /// List of Goals/Steps to complete as part of the user onboarding.
        /// </summary>
        public List<Step> stepList
        {
            get => m_StepList;
            set => m_StepList = value;
        }

        [Tooltip("Object Spawner used to detect whether the spawning goal has been achieved.")]
        [SerializeField]
        ObjectSpawner m_ObjectSpawner;

        /// <summary>
        /// Object Spawner used to detect whether the spawning goal has been achieved.
        /// </summary>
        public ObjectSpawner objectSpawner
        {
            get => m_ObjectSpawner;
            set => m_ObjectSpawner = value;
        }

        [Tooltip("The greeting prompt Game Object to show when onboarding begins.")]
        [SerializeField]
        GameObject m_GreetingPrompt;

        /// <summary>
        /// The greeting prompt Game Object to show when onboarding begins.
        /// </summary>
        public GameObject greetingPrompt
        {
            get => m_GreetingPrompt;
            set => m_GreetingPrompt = value;
        }

        [Tooltip("The Options Button to enable once the greeting prompt is dismissed.")]
        [SerializeField]
        GameObject m_OptionsButton;

        /// <summary>
        /// The Options Button to enable once the greeting prompt is dismissed.
        /// </summary>
        public GameObject optionsButton
        {
            get => m_OptionsButton;
            set => m_OptionsButton = value;
        }

        [Tooltip("The Create Button to enable once the greeting prompt is dismissed.")]
        [SerializeField]
        GameObject m_CreateButton;

        /// <summary>
        /// The Create Button to enable once the greeting prompt is dismissed.
        /// </summary>
        public GameObject createButton
        {
            get => m_CreateButton;
            set => m_CreateButton = value;
        }

        [Tooltip("The Objectives UI to enable once the greeting prompt is dismissed.")]
        [SerializeField]
        GameObject m_ObjectivesUI;

        /// <summary>
        /// The Objectives to enable once the greeting prompt is dismissed.
        /// </summary>
        public GameObject objectivesUI
        {
            get => m_ObjectivesUI;
            set => m_ObjectivesUI = value;
        }

        [Tooltip("The AR Template Menu Manager object to enable once the greeting prompt is dismissed.")]
        [SerializeField]
        ARTemplateMenuManager m_MenuManager;

        /// <summary>
        /// The AR Template Menu Manager object to enable once the greeting prompt is dismissed.
        /// </summary>
        public ARTemplateMenuManager menuManager
        {
            get => m_MenuManager;
            set => m_MenuManager = value;
        }

        const int k_NumberOfSurfacesTappedToCompleteGoal = 1;
        const string k_GoalProgressKey = "GoalProgress_";
        const string k_GreetingCompletedKey = "GreetingCompleted";
        const string k_SpawnedObjectsKey = "SpawnedObjects";

        Queue<Goal> m_OnboardingGoals;
        Coroutine m_CurrentCoroutine;
        Goal m_CurrentGoal;
        bool m_AllGoalsFinished;
        int m_SurfacesTapped;
        int m_CurrentGoalIndex = 0;
        List<GameObject> m_SpawnedObjects = new List<GameObject>();
        bool m_ObjectHasBeenMoved = false;
        List<bool> m_GoalCompletionStatus = new List<bool>();
        bool m_GreetingCompleted = false;

        void Awake()
        {
            // Load saved progress when the game starts
            LoadGoalProgress();
        }

        void Start()
        {
            // Check if greeting was already completed
            m_GreetingCompleted = PlayerPrefs.GetInt(k_GreetingCompletedKey, 0) == 1;

            if (m_GreetingCompleted)
            {
                // User has seen greeting before - hide it and show UI
                m_GreetingPrompt.SetActive(false);
                m_OptionsButton.SetActive(true);
                m_CreateButton.SetActive(true);
                m_MenuManager.enabled = true;
                m_ObjectivesUI.SetActive(true);

                // Load previously spawned objects
                LoadSpawnedObjects();

                // Automatically start coaching with saved progress
                StartCoaching();
            }
            else
            {
                // First time user - show greeting prompt, hide other UI
                m_GreetingPrompt.SetActive(true);
                m_OptionsButton.SetActive(false);
                m_CreateButton.SetActive(false);
                m_MenuManager.enabled = false;
                m_ObjectivesUI.SetActive(false);
            }
        }

        void OnApplicationPause(bool pauseStatus)
        {
            // Save spawned objects when app goes to background
            if (pauseStatus)
            {
                SaveSpawnedObjects();
            }
        }

        void OnApplicationQuit()
        {
            // Save spawned objects when app quits
            SaveSpawnedObjects();
        }

        void Update()
        {
            if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame && !m_AllGoalsFinished && (m_CurrentGoal.CurrentGoal == OnboardingGoals.FindSurfaces || m_CurrentGoal.CurrentGoal == OnboardingGoals.Hints || m_CurrentGoal.CurrentGoal == OnboardingGoals.Scale))
            {
                if (m_CurrentCoroutine != null)
                {
                    StopCoroutine(m_CurrentCoroutine);
                }
                CompleteGoal();
            }
        }

        void CompleteGoal()
        {
            // Unsubscribe from events based on current goal
            if (m_CurrentGoal.CurrentGoal == OnboardingGoals.TapSurface)
            {
                m_ObjectSpawner.objectSpawned -= OnObjectSpawned;
            }
            else if (m_CurrentGoal.CurrentGoal == OnboardingGoals.RepositionObject)
            {
                UnsubscribeFromObjectManipulation();
            }

            m_CurrentGoal.Completed = true;

            // Mark the completed step with strikethrough and green color
            MarkStepAsCompleted(m_CurrentGoalIndex);

            // Save the completion status
            SaveGoalProgress(m_CurrentGoalIndex, true);

            m_CurrentGoalIndex++;

            if (m_OnboardingGoals.Count > 0)
            {
                m_CurrentGoal = m_OnboardingGoals.Dequeue();
            }
            else
            {
                m_AllGoalsFinished = true;
                SaveAllGoalsFinished(true);
                return;
            }

            PreprocessGoal();
        }

        void MarkStepAsCompleted(int stepIndex)
        {
            if (stepIndex < 0 || stepIndex >= m_StepList.Count)
                return;

            // Get the TextMeshPro component from the step object
            TMP_Text stepText = m_StepList[stepIndex].stepObject.GetComponentInChildren<TMP_Text>();

            if (stepText != null)
            {
                // Apply strikethrough and green color using rich text tags
                stepText.text = $"<color=green><s>{m_StepList[stepIndex].originalText}</s></color>";
            }
        }

        void PreprocessGoal()
        {
            if (m_CurrentGoal.CurrentGoal == OnboardingGoals.FindSurfaces)
            {
                m_CurrentCoroutine = StartCoroutine(WaitUntilNextCard(5f));
            }
            else if (m_CurrentGoal.CurrentGoal == OnboardingGoals.Hints)
            {
                m_CurrentCoroutine = StartCoroutine(WaitUntilNextCard(6f));
            }
            else if (m_CurrentGoal.CurrentGoal == OnboardingGoals.Scale)
            {
                m_CurrentCoroutine = StartCoroutine(WaitUntilNextCard(8f));
            }
            else if (m_CurrentGoal.CurrentGoal == OnboardingGoals.TapSurface)
            {
                m_SurfacesTapped = 0;
                m_ObjectSpawner.objectSpawned += OnObjectSpawned;
            }
            else if (m_CurrentGoal.CurrentGoal == OnboardingGoals.RepositionObject)
            {
                m_ObjectHasBeenMoved = false;
                SubscribeToObjectManipulation();
            }
        }

        /// <summary>
        /// Subscribe to manipulation events for all spawned objects
        /// </summary>
        void SubscribeToObjectManipulation()
        {
            foreach (var obj in m_SpawnedObjects)
            {
                if (obj != null)
                {
                    var interactable = obj.GetComponent<XRGrabInteractable>();
                    if (interactable != null)
                    {
                        interactable.selectExited.AddListener(OnObjectMoved);
                    }
                }
            }
        }

        /// <summary>
        /// Unsubscribe from manipulation events
        /// </summary>
        void UnsubscribeFromObjectManipulation()
        {
            foreach (var obj in m_SpawnedObjects)
            {
                if (obj != null)
                {
                    var interactable = obj.GetComponent<XRGrabInteractable>();
                    if (interactable != null)
                    {
                        interactable.selectExited.RemoveListener(OnObjectMoved);
                    }
                }
            }
        }

        /// <summary>
        /// Called when an object manipulation ends (object is released after being moved)
        /// </summary>
        void OnObjectMoved(SelectExitEventArgs args)
        {
            if (!m_ObjectHasBeenMoved && m_CurrentGoal.CurrentGoal == OnboardingGoals.RepositionObject)
            {
                m_ObjectHasBeenMoved = true;
                CompleteGoal();
            }

            // Save object positions after moving
            SaveSpawnedObjects();
        }

        /// <summary>
        /// Tells the Goal Manager to wait for a specific number of seconds before completing
        /// the goal and showing the next card.
        /// </summary>
        /// <param name="seconds">The number of seconds to wait before showing the card.</param>
        /// <returns>Returns an IEnumerator for the current coroutine running.</returns>
        public IEnumerator WaitUntilNextCard(float seconds)
        {
            yield return new WaitForSeconds(seconds);

            if (!Pointer.current.press.wasPressedThisFrame)
            {
                m_CurrentCoroutine = null;
                CompleteGoal();
            }
        }

        /// <summary>
        /// Forces the completion of the current goal and moves to the next.
        /// </summary>
        public void ForceCompleteGoal()
        {
            CompleteGoal();
        }

        void OnObjectSpawned(GameObject spawnedObject)
        {
            // Track spawned objects for later manipulation detection
            if (!m_SpawnedObjects.Contains(spawnedObject))
            {
                m_SpawnedObjects.Add(spawnedObject);
            }

            // Save spawned objects after each spawn
            SaveSpawnedObjects();

            m_SurfacesTapped++;
            if (m_CurrentGoal.CurrentGoal == OnboardingGoals.TapSurface && m_SurfacesTapped >= k_NumberOfSurfacesTappedToCompleteGoal)
            {
                CompleteGoal();
            }
        }

        /// <summary>
        /// Save the completion status of a specific goal
        /// </summary>
        void SaveGoalProgress(int goalIndex, bool completed)
        {
            PlayerPrefs.SetInt(k_GoalProgressKey + goalIndex, completed ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Load saved goal progress from PlayerPrefs
        /// </summary>
        void LoadGoalProgress()
        {
            m_GoalCompletionStatus.Clear();
            for (int i = 0; i < m_StepList.Count; i++)
            {
                bool isCompleted = PlayerPrefs.GetInt(k_GoalProgressKey + i, 0) == 1;
                m_GoalCompletionStatus.Add(isCompleted);
            }

            m_AllGoalsFinished = PlayerPrefs.GetInt("AllGoalsFinished", 0) == 1;
        }

        /// <summary>
        /// Save whether all goals are finished
        /// </summary>
        void SaveAllGoalsFinished(bool finished)
        {
            PlayerPrefs.SetInt("AllGoalsFinished", finished ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Save that the greeting prompt has been completed
        /// </summary>
        void SaveGreetingCompleted()
        {
            PlayerPrefs.SetInt(k_GreetingCompletedKey, 1);
            PlayerPrefs.Save();
            m_GreetingCompleted = true;
        }

        /// <summary>
        /// Save all spawned objects to PlayerPrefs
        /// </summary>
        void SaveSpawnedObjects()
        {
            // Clean up null references
            m_SpawnedObjects.RemoveAll(obj => obj == null);

            SpawnedObjectsWrapper wrapper = new SpawnedObjectsWrapper();

            foreach (var obj in m_SpawnedObjects)
            {
                if (obj != null)
                {
                    // Find which prefab this object came from
                    int prefabIndex = FindPrefabIndex(obj);
                    if (prefabIndex >= 0)
                    {
                        SpawnedObjectData data = new SpawnedObjectData
                        {
                            prefabIndex = prefabIndex,
                            posX = obj.transform.position.x,
                            posY = obj.transform.position.y,
                            posZ = obj.transform.position.z,
                            rotX = obj.transform.rotation.x,
                            rotY = obj.transform.rotation.y,
                            rotZ = obj.transform.rotation.z,
                            rotW = obj.transform.rotation.w
                        };
                        wrapper.objects.Add(data);
                    }
                }
            }

            // Convert to JSON and save
            string json = JsonUtility.ToJson(wrapper);
            PlayerPrefs.SetString(k_SpawnedObjectsKey, json);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// Load spawned objects from PlayerPrefs and recreate them
        /// </summary>
        void LoadSpawnedObjects()
        {
            string json = PlayerPrefs.GetString(k_SpawnedObjectsKey, "");
            if (string.IsNullOrEmpty(json))
                return;

            try
            {
                SpawnedObjectsWrapper wrapper = JsonUtility.FromJson<SpawnedObjectsWrapper>(json);
                if (wrapper == null || wrapper.objects == null)
                    return;

                foreach (var data in wrapper.objects)
                {
                    // Get the prefab from ObjectSpawner's list
                    if (data.prefabIndex >= 0 && data.prefabIndex < m_ObjectSpawner.objectPrefabs.Count)
                    {
                        GameObject prefab = m_ObjectSpawner.objectPrefabs[data.prefabIndex];
                        GameObject newObject = Instantiate(prefab);

                        Vector3 position = new Vector3(data.posX, data.posY, data.posZ);
                        Quaternion rotation = new Quaternion(data.rotX, data.rotY, data.rotZ, data.rotW);

                        newObject.transform.position = position;
                        newObject.transform.rotation = rotation;

                        m_SpawnedObjects.Add(newObject);
                    }
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Failed to load spawned objects: {e.Message}");
            }
        }

        /// <summary>
        /// Find the prefab index by comparing object names
        /// </summary>
        int FindPrefabIndex(GameObject spawnedObject)
        {
            string objectName = spawnedObject.name.Replace("(Clone)", "").Trim();

            for (int i = 0; i < m_ObjectSpawner.objectPrefabs.Count; i++)
            {
                if (m_ObjectSpawner.objectPrefabs[i].name == objectName)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Reset all saved progress including greeting and spawned objects
        /// </summary>
        public void ResetAllProgress()
        {
            for (int i = 0; i < m_StepList.Count; i++)
            {
                PlayerPrefs.DeleteKey(k_GoalProgressKey + i);
            }
            PlayerPrefs.DeleteKey("AllGoalsFinished");
            PlayerPrefs.DeleteKey(k_GreetingCompletedKey);
            PlayerPrefs.DeleteKey(k_SpawnedObjectsKey);
            PlayerPrefs.Save();

            m_GoalCompletionStatus.Clear();
            m_AllGoalsFinished = false;
            m_GreetingCompleted = false;

            // Destroy all spawned objects
            foreach (var obj in m_SpawnedObjects)
            {
                if (obj != null)
                    Destroy(obj);
            }
            m_SpawnedObjects.Clear();

            // Show greeting prompt again
            m_GreetingPrompt.SetActive(true);
            m_OptionsButton.SetActive(false);
            m_CreateButton.SetActive(false);
            m_MenuManager.enabled = false;
            m_ObjectivesUI.SetActive(false);
        }

        /// <summary>
        /// Triggers a restart of the onboarding/coaching process.
        /// </summary>
        public void StartCoaching()
        {
            // Save greeting as completed when StartCoaching is called
            SaveGreetingCompleted();

            // Hide greeting prompt and show UI (in case called from Continue button)
            m_GreetingPrompt.SetActive(false);
            m_OptionsButton.SetActive(true);
            m_CreateButton.SetActive(true);
            m_MenuManager.enabled = true;
            m_ObjectivesUI.SetActive(true);

            if (m_OnboardingGoals != null)
            {
                m_OnboardingGoals.Clear();
            }

            m_OnboardingGoals = new Queue<Goal>();

            // Load saved progress
            LoadGoalProgress();

            // Determine starting step based on saved progress
            int firstIncompleteStep = -1;
            for (int i = 0; i < m_GoalCompletionStatus.Count; i++)
            {
                if (!m_GoalCompletionStatus[i])
                {
                    firstIncompleteStep = i;
                    break;
                }
            }

            // If all goals were completed, start from beginning but don't show FindSurfaces
            if (m_AllGoalsFinished || firstIncompleteStep == -1)
            {
                firstIncompleteStep = 1; // Skip FindSurfaces
            }

            // Build the goal queue starting from first incomplete goal
            if (firstIncompleteStep == 0 && !m_AllGoalsFinished)
            {
                var findSurfaceGoal = new Goal(OnboardingGoals.FindSurfaces);
                m_OnboardingGoals.Enqueue(findSurfaceGoal);
            }

            // Add remaining goals if not completed
            if (firstIncompleteStep <= 1 && (m_GoalCompletionStatus.Count <= 1 || !m_GoalCompletionStatus[1]))
            {
                var tapSurfaceGoal = new Goal(OnboardingGoals.TapSurface);
                m_OnboardingGoals.Enqueue(tapSurfaceGoal);
            }

            if (firstIncompleteStep <= 2 && (m_GoalCompletionStatus.Count <= 2 || !m_GoalCompletionStatus[2]))
            {
                var repositionGoal = new Goal(OnboardingGoals.RepositionObject);
                m_OnboardingGoals.Enqueue(repositionGoal);
            }

            if (firstIncompleteStep <= 3 && (m_GoalCompletionStatus.Count <= 3 || !m_GoalCompletionStatus[3]))
            {
                var translateHintsGoal = new Goal(OnboardingGoals.Hints);
                m_OnboardingGoals.Enqueue(translateHintsGoal);
            }

            if (firstIncompleteStep <= 4 && (m_GoalCompletionStatus.Count <= 4 || !m_GoalCompletionStatus[4]))
            {
                var scaleHintsGoal = new Goal(OnboardingGoals.Scale);
                m_OnboardingGoals.Enqueue(scaleHintsGoal);
            }

            // If there are incomplete goals, set up the current goal
            if (m_OnboardingGoals.Count > 0)
            {
                m_CurrentGoal = m_OnboardingGoals.Dequeue();
                m_AllGoalsFinished = false;
            }

            m_CurrentGoalIndex = firstIncompleteStep >= 0 ? firstIncompleteStep : 0;

            // Show all steps at once and apply completion status
            for (int i = 0; i < m_StepList.Count; i++)
            {
                m_StepList[i].stepObject.SetActive(true);

                // Store the original text for each step
                TMP_Text stepText = m_StepList[i].stepObject.GetComponentInChildren<TMP_Text>();
                if (stepText != null)
                {
                    if (string.IsNullOrEmpty(m_StepList[i].originalText))
                    {
                        m_StepList[i].originalText = stepText.text;
                    }

                    // Apply completed state if it was previously completed
                    if (i < m_GoalCompletionStatus.Count && m_GoalCompletionStatus[i])
                    {
                        stepText.text = $"<color=green><s>{m_StepList[i].originalText}</s></color>";
                    }
                }
            }

            if (m_OnboardingGoals.Count > 0)
            {
                PreprocessGoal();
            }
        }
    }
}