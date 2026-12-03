using UnityEditor;
using UnityEngine;

// Makes the AudioManager inspector say which moments of the game have no sound.
//
// Each slot shows its state on its own line — EMPTY, FMOD, or the number of
// audio files in it — and the top of the inspector counts the empty ones and
// can hide everything that is already done, so filling the gaps is a list to
// work down rather than 130 foldouts to open one by one.
//
// To give a slot a sound: open it and drop .wav / .ogg / .mp3 files onto
// Clips (several = a random one each time), or pick an FMOD event as before.
[CustomPropertyDrawer(typeof(SoundGroup))]
public class SoundGroupDrawer : PropertyDrawer
{
    private static readonly Color Empty = new Color(0.85f, 0.35f, 0.3f);
    private static readonly Color Done = new Color(0.45f, 0.75f, 0.4f);

    public static bool IsEmpty(SerializedProperty group, out string state)
    {
        bool fmod = HasFmod(group.FindPropertyRelative("fmodEvent"));
        int files = 0;
        var clips = group.FindPropertyRelative("clips");
        if (clips != null)
            for (int i = 0; i < clips.arraySize; i++)
                if (clips.GetArrayElementAtIndex(i).objectReferenceValue != null) files++;
        if (fmod && files > 0) state = $"FMOD + {files} file(s)";
        else if (fmod) state = "FMOD";
        else if (files > 0) state = files == 1 ? "1 file" : $"{files} files";
        else state = "EMPTY";
        return !fmod && files == 0;
    }

    private static bool HasFmod(SerializedProperty ev)
    {
        if (ev == null) return false;
        var guid = ev.FindPropertyRelative("Guid");
        if (guid != null)
            for (int i = 1; i <= 4; i++)
            {
                var d = guid.FindPropertyRelative("Data" + i);
                if (d != null && d.intValue != 0) return true;
            }
        var path = ev.FindPropertyRelative("Path");
        return path != null && !string.IsNullOrEmpty(path.stringValue);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float h = EditorGUIUtility.singleLineHeight;
        if (!property.isExpanded) return h;
        foreach (var name in new[] { "fmodEvent", "clips", "volume", "pitch", "loop" })
        {
            var p = property.FindPropertyRelative(name);
            if (p != null) h += EditorGUI.GetPropertyHeight(p, true) + EditorGUIUtility.standardVerticalSpacing;
        }
        return h;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        bool empty = IsEmpty(property, out string state);

        var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
        var stateRect = new Rect(line.xMax - 110f, line.y, 110f, line.height);
        var foldRect = new Rect(line.x, line.y, line.width - 114f, line.height);
        property.isExpanded = EditorGUI.Foldout(foldRect, property.isExpanded, label, true);

        var style = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleRight };
        style.normal.textColor = empty ? Empty : Done;
        EditorGUI.LabelField(stateRect, state, style);

        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;
            float y = line.yMax + EditorGUIUtility.standardVerticalSpacing;
            foreach (var name in new[] { "fmodEvent", "clips", "volume", "pitch", "loop" })
            {
                var p = property.FindPropertyRelative(name);
                if (p == null) continue;
                float h = EditorGUI.GetPropertyHeight(p, true);
                EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), p, true);
                y += h + EditorGUIUtility.standardVerticalSpacing;
            }
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }
}

[CustomEditor(typeof(AudioManager))]
public class AudioManagerEditor : Editor
{
    private const string OnlyEmptyKey = "HollowSiege.AudioManager.OnlyEmpty";

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        int total = 0, empty = 0;
        var it = serializedObject.GetIterator();
        for (bool enter = true; it.NextVisible(enter); enter = false)
        {
            if (it.type != nameof(SoundGroup)) continue;
            total++;
            if (SoundGroupDrawer.IsEmpty(it, out _)) empty++;
        }

        EditorGUILayout.HelpBox(
            $"{empty} of {total} sound slots are EMPTY — the game is silent at those moments.\n" +
            "Open a slot and drop .wav / .ogg / .mp3 files onto Clips (several = a random one each time), " +
            "or pick an FMOD event. Tick Loop for ambience beds.",
            empty > 0 ? MessageType.Warning : MessageType.Info);

        bool onlyEmpty = EditorPrefs.GetBool(OnlyEmptyKey, false);
        bool next = EditorGUILayout.ToggleLeft("Show only empty slots", onlyEmpty);
        if (next != onlyEmpty) EditorPrefs.SetBool(OnlyEmptyKey, next);
        EditorGUILayout.Space();

        it = serializedObject.GetIterator();
        for (bool enter = true; it.NextVisible(enter); enter = false)
        {
            if (it.name == "m_Script") continue;
            if (next && (it.type != nameof(SoundGroup) || !SoundGroupDrawer.IsEmpty(it, out _))) continue;
            EditorGUILayout.PropertyField(it, true);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
