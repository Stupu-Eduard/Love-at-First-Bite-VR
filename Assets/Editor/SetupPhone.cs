#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Turns the decorative phone of the open scene into the messaging phone: adds <see cref="PhoneMessenger"/> (and its
/// AudioSource) to the grabbable object named "Phone" and links it to the conversation asset, which is created with
/// the default text when it does not exist yet.
/// It also runs by itself when Play is pressed and the phone has no PhoneMessenger yet.
/// Menu: Tools > Love at First Bite > Setup Phone
/// </summary>
public static class SetupPhone
{
    const string PhoneName = "Phone";
    const string DataFolder = "Assets/Data";
    const string ConversationPath = DataFolder + "/PhoneConversation_Default.asset";

    [InitializeOnLoadMethod]
    static void HookPlayMode()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingEditMode) return;

        var phone = FindPhone();
        if (phone == null || phone.GetComponent<PhoneMessenger>() != null) return;

        Setup(phone);
        Debug.Log("[Phone] The phone had no PhoneMessenger, so it was set up for this Play. " +
                  "Stop Play and save the scene with Ctrl+S to keep it.", phone);
    }

    [MenuItem("Tools/Love at First Bite/Setup Phone")]
    static void SetupFromMenu()
    {
        var phone = FindPhone();
        if (phone == null)
        {
            Debug.LogError($"[Phone] No grabbable object named '{PhoneName}' in the open scene. Open SampleScene first.");
            return;
        }

        Setup(phone);
        Selection.activeGameObject = phone;
        Debug.Log($"[Phone] Phone ready. Messages: {ConversationPath}. Save the scene with Ctrl+S.", phone);
    }

    static void Setup(GameObject phone)
    {
        var conversation = LoadOrCreateConversation();

        var messenger = phone.GetComponent<PhoneMessenger>();
        if (messenger == null) messenger = Undo.AddComponent<PhoneMessenger>(phone);

        var serialized = new SerializedObject(messenger);
        var property = serialized.FindProperty("m_Conversation");
        if (property.objectReferenceValue == null)
        {
            property.objectReferenceValue = conversation;
            serialized.ApplyModifiedProperties();
        }

        if (phone.GetComponent<BoxCollider>() == null)
            Debug.LogWarning("[Phone] The phone has no BoxCollider on its root, so the screen size is a guess.", phone);

        EditorSceneManager.MarkSceneDirty(phone.scene);
    }

    static GameObject FindPhone()
    {
        foreach (var grab in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (grab.name == PhoneName) return grab.gameObject;
        }
        return null;
    }

    static PhoneConversation LoadOrCreateConversation()
    {
        var conversation = AssetDatabase.LoadAssetAtPath<PhoneConversation>(ConversationPath);
        if (conversation != null) return conversation;

        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets", "Data");

        conversation = PhoneConversation.CreateDefault();
        AssetDatabase.CreateAsset(conversation, ConversationPath);
        AssetDatabase.SaveAssets();
        return conversation;
    }
}
#endif
