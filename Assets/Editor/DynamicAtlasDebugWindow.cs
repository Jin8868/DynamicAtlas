using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UI.Core.DynamicAtlas;
using UnityEditor;
using UnityEngine;

public class DynamicAtlasDebugWindow : EditorWindow
{
    private const float AtlasPreviewSize = 320f;
    private const float AtlasRefWidth = 58f;
    private const float SceneRefWidth = 58f;
    private const float UvWidth = 112f;
    private const float SizeWidth = 72f;
    private const float StatusWidth = 62f;
    private const float ActiveWidth = 70f;

    private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.NonPublic;

    private readonly List<AtlasView> m_atlases = new List<AtlasView>();
    private readonly Dictionary<string, List<DynamicRawImage>> m_sceneRefs = new Dictionary<string, List<DynamicRawImage>>();
    private readonly Dictionary<int, bool> m_foldouts = new Dictionary<int, bool>();

    private FieldInfo m_managerAtlasListField;
    private FieldInfo m_atlasMainTextureField;
    private FieldInfo m_atlasRefCountField;
    private FieldInfo m_rawImageNameField;

    private Vector2 m_scroll;
    private bool m_autoRefresh = true;
    private double m_nextRefreshTime;
    private string m_filter = string.Empty;

    [MenuItem("Tools/Dynamic Atlas/Debugger")]
    public static void Open()
    {
        GetWindow<DynamicAtlasDebugWindow>("Dynamic Atlas");
    }

    private void OnEnable()
    {
        CacheReflection();
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        Refresh();
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
    }

    private void Update()
    {
        if (!m_autoRefresh || EditorApplication.timeSinceStartup < m_nextRefreshTime)
        {
            return;
        }

        m_nextRefreshTime = EditorApplication.timeSinceStartup + 1d;
        Refresh();
        Repaint();
    }

    private void OnGUI()
    {
        DrawToolbar();

        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Dynamic atlases are generated at runtime. Enter Play Mode to inspect the current RenderTexture and references.", MessageType.Info);
        }

        m_scroll = EditorGUILayout.BeginScrollView(m_scroll);
        DrawLeakSummary();

        if (m_atlases.Count == 0)
        {
            EditorGUILayout.HelpBox("No dynamic atlas instance is currently alive.", MessageType.None);
        }

        foreach (AtlasView atlas in m_atlases)
        {
            DrawAtlas(atlas);
        }

        DrawMissingAtlasRefs();
        EditorGUILayout.EndScrollView();
    }

    private void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(70)))
        {
            Refresh();
        }

        m_autoRefresh = GUILayout.Toggle(m_autoRefresh, "Auto", EditorStyles.toolbarButton, GUILayout.Width(45));
        GUILayout.Label("Filter", GUILayout.Width(35));
        m_filter = GUILayout.TextField(m_filter, EditorStyles.toolbarTextField, GUILayout.MinWidth(120));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();
    }

    private void DrawLeakSummary()
    {
        int suspectCount = 0;
        foreach (AtlasView atlas in m_atlases)
        {
            foreach (TextureEntryView entry in atlas.entries)
            {
                if (IsLeakSuspect(entry))
                {
                    suspectCount++;
                }
            }
        }

        MessageType type = suspectCount > 0 ? MessageType.Warning : MessageType.Info;
        string message = suspectCount > 0
            ? $"Found {suspectCount} suspect texture entry(s): atlas refCount differs from scene DynamicRawImage references, or scene references are zero."
            : "No obvious leak found: atlas refCount matches scene DynamicRawImage references.";
        EditorGUILayout.HelpBox(message, type);
    }

    private void DrawAtlas(AtlasView atlas)
    {
        int key = atlas.index;
        if (!m_foldouts.ContainsKey(key))
        {
            m_foldouts[key] = true;
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        m_foldouts[key] = EditorGUILayout.Foldout(m_foldouts[key], $"Atlas {atlas.index}  Entries: {atlas.entries.Count}", true);
        if (!m_foldouts[key])
        {
            EditorGUILayout.EndVertical();
            return;
        }

        DrawAtlasTexture(atlas);
        DrawAtlasEntries(atlas);
        EditorGUILayout.EndVertical();
    }

    private void DrawAtlasTexture(AtlasView atlas)
    {
        if (atlas.texture == null)
        {
            EditorGUILayout.HelpBox("RenderTexture is null or has been released.", MessageType.Warning);
            return;
        }

        float scale = Mathf.Min(AtlasPreviewSize / atlas.texture.width, AtlasPreviewSize / atlas.texture.height);
        Rect textureRect = GUILayoutUtility.GetRect(atlas.texture.width * scale, atlas.texture.height * scale, GUILayout.ExpandWidth(false));
        EditorGUI.DrawPreviewTexture(textureRect, atlas.texture, null, ScaleMode.ScaleToFit);

        Handles.BeginGUI();
        foreach (TextureEntryView entry in atlas.entries)
        {
            DrawEntryOverlay(textureRect, atlas.texture, entry);
        }
        Handles.EndGUI();
    }

    private void DrawEntryOverlay(Rect previewRect, Texture texture, TextureEntryView entry)
    {
        if (texture.width <= 0 || texture.height <= 0 || entry.rect == null)
        {
            return;
        }

        Rect rect = entry.rect.rect;
        float x = previewRect.x + rect.x / texture.width * previewRect.width;
        float y = previewRect.y + (1f - (rect.y + rect.height) / texture.height) * previewRect.height;
        float width = rect.width / texture.width * previewRect.width;
        float height = rect.height / texture.height * previewRect.height;
        Rect guiRect = new Rect(x, y, width, height);

        Color color = IsLeakSuspect(entry) ? Color.red : Color.green;
        Handles.color = color;
        Handles.DrawSolidRectangleWithOutline(guiRect, new Color(color.r, color.g, color.b, 0.08f), color);
    }

    private void DrawAtlasEntries(AtlasView atlas)
    {
        EditorGUILayout.Space(4);
        DrawEntryHeader();

        foreach (TextureEntryView entry in atlas.entries)
        {
            if (!PassesFilter(entry.path))
            {
                continue;
            }

            DrawEntry(entry);
        }
    }

    private void DrawEntryHeader()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.miniBoldLabel);
        GUILayout.Label("Path", GUILayout.MinWidth(80));
        GUILayout.Label("Atlas", GUILayout.Width(AtlasRefWidth));
        GUILayout.Label("Scene", GUILayout.Width(SceneRefWidth));
        GUILayout.Label("UV Pos", GUILayout.Width(UvWidth));
        GUILayout.Label("Size(px)", GUILayout.Width(SizeWidth));
        GUILayout.Label("State", GUILayout.Width(StatusWidth));
        EditorGUILayout.EndHorizontal();
    }

    private void DrawEntry(TextureEntryView entry)
    {
        bool suspect = IsLeakSuspect(entry);
        Color previousColor = GUI.color;
        if (suspect)
        {
            GUI.color = new Color(1f, 0.75f, 0.75f);
        }

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        Rect rowRect = EditorGUILayout.BeginHorizontal();
        GUIContent pathContent = new GUIContent(entry.path, entry.path);
        GUILayout.Label(pathContent, EditorStyles.label, GUILayout.MinWidth(80));
        GUILayout.Label(entry.atlasRefCount.ToString(), GUILayout.Width(AtlasRefWidth));
        GUILayout.Label(entry.sceneRefs.Count.ToString(), GUILayout.Width(SceneRefWidth));
        GUILayout.Label(FormatUvPosition(entry), GUILayout.Width(UvWidth));
        GUILayout.Label(FormatSize(entry.rect), GUILayout.Width(SizeWidth));
        GUILayout.Label(suspect ? "Suspect" : "OK", GUILayout.Width(StatusWidth));
        EditorGUILayout.EndHorizontal();
        GUI.color = previousColor;

        HandleRowDoubleClick(rowRect, entry);

        foreach (DynamicRawImage image in entry.sceneRefs)
        {
            DrawSceneRef(image);
        }

        EditorGUILayout.EndVertical();
    }

    private void DrawSceneRef(DynamicRawImage image)
    {
        if (image == null)
        {
            return;
        }

        Rect rowRect = EditorGUILayout.BeginHorizontal();
        GUILayout.Space(18);
        GUIContent nameContent = new GUIContent(GetHierarchyPath(image.gameObject), image.gameObject.name);
        GUILayout.Label(nameContent, EditorStyles.label, GUILayout.MinWidth(80));
        if (GUILayout.Button("Select", GUILayout.Width(58)))
        {
            SelectGameObject(image.gameObject);
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(36);
        DrawActiveState(image.gameObject.activeInHierarchy);
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        if (Event.current.type == EventType.MouseDown && Event.current.clickCount == 2 && rowRect.Contains(Event.current.mousePosition))
        {
            SelectGameObject(image.gameObject);
            Event.current.Use();
        }
    }

    private void DrawMissingAtlasRefs()
    {
        bool drewHeader = false;
        foreach (KeyValuePair<string, List<DynamicRawImage>> pair in m_sceneRefs)
        {
            if (!PassesFilter(pair.Key) || HasAtlasEntry(pair.Key))
            {
                continue;
            }

            if (!drewHeader)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("Scene refs not in atlas", EditorStyles.boldLabel);
                drewHeader = true;
            }

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(pair.Key, $"Scene Ref: {pair.Value.Count}");
            foreach (DynamicRawImage image in pair.Value)
            {
                DrawSceneRef(image);
            }
            EditorGUILayout.EndVertical();
        }
    }

    private void HandleRowDoubleClick(Rect rowRect, TextureEntryView entry)
    {
        if (Event.current.type != EventType.MouseDown || Event.current.clickCount != 2 || !rowRect.Contains(Event.current.mousePosition))
        {
            return;
        }

        if (entry.sceneRefs.Count > 0 && entry.sceneRefs[0] != null)
        {
            SelectGameObject(entry.sceneRefs[0].gameObject);
        }

        Event.current.Use();
    }

    private void SelectGameObject(GameObject target)
    {
        Selection.activeGameObject = target;
        EditorGUIUtility.PingObject(target);
        if (SceneView.lastActiveSceneView != null)
        {
            SceneView.lastActiveSceneView.FrameSelected();
        }
    }

    private void DrawActiveState(bool isActive)
    {
        Rect rect = GUILayoutUtility.GetRect(ActiveWidth, EditorGUIUtility.singleLineHeight, GUILayout.Width(ActiveWidth));
        Color previousColor = GUI.color;
        Color backgroundColor = isActive ? new Color(0.18f, 0.58f, 0.25f) : new Color(0.58f, 0.2f, 0.16f);
        GUIStyle stateStyle = new GUIStyle(EditorStyles.miniBoldLabel)
        {
            alignment = TextAnchor.MiddleCenter
        };
        stateStyle.normal.textColor = Color.white;

        EditorGUI.DrawRect(rect, backgroundColor);
        GUI.color = Color.white;
        GUI.Label(rect, isActive ? "ACTIVE" : "INACTIVE", stateStyle);
        GUI.color = previousColor;
    }

    private string FormatUvPosition(TextureEntryView entry)
    {
        if (entry.rect == null || entry.atlasTexture == null || entry.atlasTexture.width <= 0 || entry.atlasTexture.height <= 0)
        {
            return "null";
        }

        float u = (float)entry.rect.x / entry.atlasTexture.width;
        float v = (float)entry.rect.y / entry.atlasTexture.height;
        return $"{u:0.###},{v:0.###}";
    }

    private string FormatSize(IntRect rect)
    {
        if (rect == null)
        {
            return "null";
        }

        return $"{rect.width}x{rect.height}";
    }

    private string GetHierarchyPath(GameObject gameObject)
    {
        if (gameObject == null)
        {
            return "Missing";
        }

        Transform current = gameObject.transform;
        string path = current.name;
        while (current.parent != null)
        {
            current = current.parent;
            path = current.name + "/" + path;
        }

        return path;
    }

    private void Refresh()
    {
        CacheReflection();
        m_atlases.Clear();
        m_sceneRefs.Clear();

        if (!IsReflectionReady())
        {
            return;
        }

        BuildSceneRefs();
        BuildAtlasViews();
    }

    private void BuildSceneRefs()
    {
        DynamicRawImage[] images = FindObjectsOfType<DynamicRawImage>(true);
        foreach (DynamicRawImage image in images)
        {
            if (image == null || string.IsNullOrEmpty(image.imagePath))
            {
                continue;
            }

            string imageName = m_rawImageNameField.GetValue(image) as string;
            if (string.IsNullOrEmpty(imageName))
            {
                continue;
            }

            string fullPath = image.GetTextureFullPath(imageName);
            if (!m_sceneRefs.TryGetValue(fullPath, out List<DynamicRawImage> refs))
            {
                refs = new List<DynamicRawImage>();
                m_sceneRefs.Add(fullPath, refs);
            }

            refs.Add(image);
        }
    }

    private void BuildAtlasViews()
    {
        DynamicAtlasManager manager = DynamicAtlasManager.Instance;
        IList atlasList = m_managerAtlasListField.GetValue(manager) as IList;
        if (atlasList == null)
        {
            return;
        }

        for (int i = 0; i < atlasList.Count; i++)
        {
            DynamicAtlas atlas = atlasList[i] as DynamicAtlas;
            if (atlas == null)
            {
                continue;
            }

            AtlasView view = new AtlasView
            {
                index = i,
                texture = m_atlasMainTextureField.GetValue(atlas) as Texture
            };

            IDictionary refCountDic = m_atlasRefCountField.GetValue(atlas) as IDictionary;
            if (refCountDic != null)
            {
                foreach (DictionaryEntry item in refCountDic)
                {
                    string path = item.Key as string;
                    object refInfo = item.Value;
                    if (string.IsNullOrEmpty(path) || refInfo == null)
                    {
                        continue;
                    }

                    TextureEntryView entry = new TextureEntryView
                    {
                        path = path,
                        rect = GetPublicField<IntRect>(refInfo, "rect"),
                        atlasRefCount = GetPublicField<int>(refInfo, "refCount"),
                        atlasTexture = view.texture
                    };

                    if (m_sceneRefs.TryGetValue(path, out List<DynamicRawImage> refs))
                    {
                        entry.sceneRefs.AddRange(refs);
                    }

                    view.entries.Add(entry);
                }
            }

            view.entries.Sort((a, b) => string.Compare(a.path, b.path, StringComparison.Ordinal));
            m_atlases.Add(view);
        }
    }

    private T GetPublicField<T>(object target, string fieldName)
    {
        FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public);
        if (field == null)
        {
            return default;
        }

        object value = field.GetValue(target);
        return value is T typedValue ? typedValue : default;
    }

    private bool IsLeakSuspect(TextureEntryView entry)
    {
        return entry.sceneRefs.Count == 0 || entry.atlasRefCount != entry.sceneRefs.Count;
    }

    private bool HasAtlasEntry(string path)
    {
        foreach (AtlasView atlas in m_atlases)
        {
            foreach (TextureEntryView entry in atlas.entries)
            {
                if (entry.path == path)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool PassesFilter(string path)
    {
        return string.IsNullOrEmpty(m_filter) || path.IndexOf(m_filter, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void CacheReflection()
    {
        m_managerAtlasListField = typeof(DynamicAtlasManager).GetField("m_atlasList", InstanceFlags);
        m_atlasMainTextureField = typeof(DynamicAtlas).GetField("m_MainTexture", InstanceFlags);
        m_atlasRefCountField = typeof(DynamicAtlas).GetField("m_texutreRefCountDic", InstanceFlags);
        m_rawImageNameField = typeof(DynamicRawImage).GetField("m_imageName", InstanceFlags);

        if (!IsReflectionReady())
        {
            Debug.LogError("[DynamicAtlasDebugWindow] Reflection cache failed. Runtime field names may have changed.");
        }
    }

    private bool IsReflectionReady()
    {
        return m_managerAtlasListField != null
            && m_atlasMainTextureField != null
            && m_atlasRefCountField != null
            && m_rawImageNameField != null;
    }

    private void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        Refresh();
        Repaint();
    }

    private class AtlasView
    {
        public int index;
        public Texture texture;
        public readonly List<TextureEntryView> entries = new List<TextureEntryView>();
    }

    private class TextureEntryView
    {
        public string path;
        public IntRect rect;
        public Texture atlasTexture;
        public int atlasRefCount;
        public readonly List<DynamicRawImage> sceneRefs = new List<DynamicRawImage>();
    }
}
