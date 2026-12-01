using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Configura automaticamente (uma vez) o sprite flutuante do inimigo, a barra de vida e a vida da protagonista.
// Para refazer: menu Tools > Inimigo e Vida > Configurar novamente.
[InitializeOnLoad]
public static class InimigoEVidaSetup
{
    const string EnemySpritePath = "Assets/Art/Inimigo/inimigo_1.png";
    const string UiRoot = "Assets/Art/UI/Vida";
    const string MoonPath = UiRoot + "/Lua_Cheia.png";
    const string SunPath = UiRoot + "/Sol_Vazio.png";
    const string Rays1Path = UiRoot + "/Sol_Brilho_1.png";
    const string Rays2Path = UiRoot + "/Sol_Brilho_2.png";
    const string ScenePath = "Assets/Scenes/projeto.unity";

    // O megafone tem 279 px de largura: 175 px por unidade = ~1,6 unidade de largura.
    const float EnemyPixelsPerUnit = 175f;
    static readonly Vector2 EnemyColliderSize = new Vector2(1.5f, 1.35f);
    const int HeartCount = 5;
    static readonly Vector2 IconSize = new Vector2(78f, 80f); // ícones de 52x53 px ampliados 1,5x

    static string DoneKey => "InimigoEVidaSetup_Done_" + Application.dataPath;
    static double startTime;

    static InimigoEVidaSetup()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        startTime = EditorApplication.timeSinceStartup;
        EditorApplication.delayCall += TryAutoRun;
    }

    static void TryAutoRun()
    {
        bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating ||
                    EditorApplication.isPlayingOrWillChangePlaymode;
        bool ready = File.Exists(EnemySpritePath) && File.Exists(MoonPath) && File.Exists(SunPath) &&
                     AssetDatabase.LoadAssetAtPath<Texture2D>(EnemySpritePath) != null &&
                     AssetDatabase.LoadAssetAtPath<Texture2D>(MoonPath) != null;
        if (busy || !ready)
        {
            if (!ready && !busy) AssetDatabase.Refresh();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup - startTime < 60)
                EditorApplication.delayCall += TryAutoRun;
            else
                Debug.LogWarning("[Inimigo e Vida] Sprites não encontrados. Use Tools > Inimigo e Vida > Configurar novamente.");
            return;
        }
        if (Run()) EditorPrefs.SetBool(DoneKey, true);
    }

    [MenuItem("Tools/Inimigo e Vida/Configurar novamente")]
    static void RunFromMenu() { if (Run()) EditorPrefs.SetBool(DoneKey, true); }

    static bool Run()
    {
        // 1) Importação dos sprites
        ConfigureSprite(EnemySpritePath, EnemyPixelsPerUnit);
        foreach (var p in new[] { MoonPath, SunPath, Rays1Path, Rays2Path }) ConfigureSprite(p, 100f);

        var enemySprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnemySpritePath);
        var moon = AssetDatabase.LoadAssetAtPath<Sprite>(MoonPath);
        var sun = AssetDatabase.LoadAssetAtPath<Sprite>(SunPath);
        var rays1 = AssetDatabase.LoadAssetAtPath<Sprite>(Rays1Path);
        var rays2 = AssetDatabase.LoadAssetAtPath<Sprite>(Rays2Path);
        if (enemySprite == null || moon == null || sun == null)
        {
            Debug.LogError("[Inimigo e Vida] Não consegui carregar os sprites.");
            return false;
        }

        // 2) Garante que a cena da fase está aberta
        var player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        if (player == null && File.Exists(ScenePath))
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(ScenePath);
            player = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
        }
        if (player == null)
        {
            Debug.LogError("[Inimigo e Vida] Não achei o Player na cena.");
            return false;
        }

        // 3) Inimigos: sprite num filho "Visual" que flutua
        var enemies = Object.FindObjectsByType<Enemy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var enemy in enemies)
        {
            var go = enemy.gameObject;
            Undo.RecordObject(go.transform, "Inimigo");
            go.transform.localScale = Vector3.one;

            Material mat = null;
            var oldSr = go.GetComponent<SpriteRenderer>();
            if (oldSr != null)
            {
                mat = oldSr.sharedMaterial;
                Undo.DestroyObjectImmediate(oldSr);
            }

            var visualT = go.transform.Find("Visual");
            if (visualT == null)
            {
                var visualGo = new GameObject("Visual");
                Undo.RegisterCreatedObjectUndo(visualGo, "Inimigo visual");
                visualGo.transform.SetParent(go.transform, false);
                visualT = visualGo.transform;
            }
            visualT.localPosition = Vector3.zero;
            visualT.localScale = Vector3.one;
            var sr = visualT.GetComponent<SpriteRenderer>();
            if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(visualT.gameObject);
            sr.sprite = enemySprite;
            if (mat != null) sr.sharedMaterial = mat;
            sr.sortingOrder = 1;

            var box = go.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                Undo.RecordObject(box, "Inimigo colisor");
                box.size = EnemyColliderSize;
                box.offset = Vector2.zero;
            }

            var ev = go.GetComponent<EnemyVisual>();
            if (ev == null) ev = Undo.AddComponent<EnemyVisual>(go);
            ev.visual = visualT;
            ev.spriteFacesLeft = true;

            go.SetActive(true);
            EditorUtility.SetDirty(go);
        }

        // 4) Vida da protagonista
        if (player.GetComponent<PlayerHealth>() == null) Undo.AddComponent<PlayerHealth>(player.gameObject);
        var health = player.GetComponent<PlayerHealth>();

        // 5) HUD com a barra de vida
        var oldHud = GameObject.Find("HUD");
        if (oldHud != null) Undo.DestroyObjectImmediate(oldHud);

        var hud = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(hud, "HUD");
        var canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = hud.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var bar = new GameObject("BarraDeVida", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(HealthBar));
        bar.transform.SetParent(hud.transform, false);
        var barRt = (RectTransform)bar.transform;
        barRt.anchorMin = barRt.anchorMax = barRt.pivot = new Vector2(0, 1);
        barRt.anchoredPosition = new Vector2(40, -40);
        barRt.sizeDelta = new Vector2(HeartCount * IconSize.x + (HeartCount - 1) * 6f, IconSize.y);
        var layout = bar.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        var icons = new Image[HeartCount];
        for (int i = 0; i < HeartCount; i++)
        {
            var icon = new GameObject("Vida_" + (i + 1), typeof(RectTransform), typeof(Image));
            icon.transform.SetParent(bar.transform, false);
            ((RectTransform)icon.transform).sizeDelta = IconSize;
            var img = icon.GetComponent<Image>();
            img.sprite = moon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            icons[i] = img;
        }

        var hb = bar.GetComponent<HealthBar>();
        hb.player = health;
        hb.icons = icons;
        hb.fullSprite = moon;
        hb.emptySprite = sun;
        hb.loseFrames = (rays1 != null && rays2 != null) ? new[] { rays1, rays2 } : new Sprite[0];
        EditorUtility.SetDirty(hb);

        // 6) Salva
        EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        EditorSceneManager.SaveScene(player.gameObject.scene);
        Debug.Log("[Inimigo e Vida] Inimigo, barra de vida e vida da protagonista configurados.");
        EditorUtility.DisplayDialog("Inimigo e Vida",
            "Sprite do inimigo, barra de vida e sistema de vida configurados, e cena salva.\n\nAperte Play para testar.", "OK");
        return true;
    }

    static void ConfigureSprite(string path, float ppu)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.textureType = TextureImporterType.Sprite;
        ti.spriteImportMode = SpriteImportMode.Single;
        ti.spritePixelsPerUnit = ppu;
        ti.mipmapEnabled = false;
        ti.filterMode = FilterMode.Bilinear;
        ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        var s = new TextureImporterSettings();
        ti.ReadTextureSettings(s);
        s.spriteAlignment = (int)SpriteAlignment.Center;
        s.spriteMeshType = SpriteMeshType.FullRect;
        ti.SetTextureSettings(s);
        ti.SaveAndReimport();
    }
}
