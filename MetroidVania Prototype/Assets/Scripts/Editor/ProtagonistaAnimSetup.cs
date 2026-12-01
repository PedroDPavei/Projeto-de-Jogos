using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Configura automaticamente os sprites e animações da protagonista.
// Roda sozinho uma vez quando o Unity compila este script (se o Animator Controller ainda não existir).
// Para refazer tudo: menu Tools > Protagonista > Recriar animações.
[InitializeOnLoad]
public static class ProtagonistaAnimSetup
{
    const string ArtRoot = "Assets/Art/Protagonista";
    const string AnimRoot = "Assets/Animations/Protagonista";
    const string ControllerPath = AnimRoot + "/Protagonista.controller";
    const string ScenePath = "Assets/Scenes/projeto.unity";

    // A personagem ocupa ~464 px de altura no PNG de 500 px.
    // 464 px por unidade = 1 unidade de altura, o mesmo tamanho do quadrado/colisor atual do Player.
    // Diminua este número para deixá-la maior (lembre de aumentar o BoxCollider2D junto).
    const float PixelsPerUnit = 464f;
    // Pivô com os pés da personagem na base do colisor.
    static readonly Vector2 Pivot = new Vector2(0.5f, 0.482f);

    struct ClipDef
    {
        public string Name, Folder; public float Fps; public bool Loop;
        public ClipDef(string n, string f, float fps, bool loop) { Name = n; Folder = f; Fps = fps; Loop = loop; }
    }

    static readonly ClipDef[] Clips =
    {
        new ClipDef("Idle",   "idle",   4f,  true),
        new ClipDef("Walk",   "walk",   8f,  true),
        new ClipDef("Jump",   "jump",   1f,  true),
        new ClipDef("Dash",   "dash",   1f,  true),
        new ClipDef("Attack", "attack", 12f, false),
    };

    static double startTime;

    static ProtagonistaAnimSetup()
    {
        if (File.Exists(ControllerPath)) return; // já configurado
        startTime = EditorApplication.timeSinceStartup;
        EditorApplication.delayCall += TryAutoRun;
    }

    static void TryAutoRun()
    {
        bool busy = EditorApplication.isCompiling || EditorApplication.isUpdating ||
                    EditorApplication.isPlayingOrWillChangePlaymode;
        bool spritesReady = AssetDatabase.IsValidFolder(ArtRoot) &&
                            AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot }).Length >= Clips.Length;

        if (busy || !spritesReady)
        {
            if (!spritesReady && !busy) AssetDatabase.Refresh();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup - startTime < 60)
                EditorApplication.delayCall += TryAutoRun;
            else
                Debug.LogWarning("[Protagonista] Não encontrei os sprites em " + ArtRoot +
                                 ". Use Tools > Protagonista > Recriar animações depois de importá-los.");
            return;
        }
        Run();
    }

    [MenuItem("Tools/Protagonista/Recriar animações")]
    public static void Run()
    {
        // 1) Configurações de importação dos sprites
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtRoot }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = PixelsPerUnit;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom;
            s.spritePivot = Pivot;
            s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
        }

        // 2) Clipes de animação
        EnsureFolder(AnimRoot);
        var clips = new Dictionary<string, AnimationClip>();
        foreach (var def in Clips)
        {
            var sprites = LoadSprites(ArtRoot + "/" + def.Folder);
            if (sprites.Count == 0)
            {
                Debug.LogError("[Protagonista] Nenhum sprite em " + ArtRoot + "/" + def.Folder);
                return;
            }
            string clipPath = AnimRoot + "/" + def.Name + ".anim";
            AssetDatabase.DeleteAsset(clipPath);

            var clip = new AnimationClip { frameRate = def.Fps };
            var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
            var keys = new List<ObjectReferenceKeyframe>();
            for (int i = 0; i < sprites.Count; i++)
                keys.Add(new ObjectReferenceKeyframe { time = i / def.Fps, value = sprites[i] });
            // repete o último quadro no fim para ele durar o mesmo tempo que os outros
            keys.Add(new ObjectReferenceKeyframe { time = sprites.Count / def.Fps, value = sprites[sprites.Count - 1] });
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = def.Loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, clipPath);
            clips[def.Name] = clip;
        }

        // 3) Animator Controller com estados e transições
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter(new AnimatorControllerParameter { name = "Speed", type = AnimatorControllerParameterType.Float });
        ctrl.AddParameter(new AnimatorControllerParameter { name = "IsGrounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
        ctrl.AddParameter(new AnimatorControllerParameter { name = "IsDashing", type = AnimatorControllerParameterType.Bool });
        ctrl.AddParameter(new AnimatorControllerParameter { name = "Attack", type = AnimatorControllerParameterType.Trigger });

        var sm = ctrl.layers[0].stateMachine;
        var idle   = AddState(sm, "Idle",   clips["Idle"],   new Vector3(300, 0));
        var walk   = AddState(sm, "Walk",   clips["Walk"],   new Vector3(550, 0));
        var jump   = AddState(sm, "Jump",   clips["Jump"],   new Vector3(300, 150));
        var dash   = AddState(sm, "Dash",   clips["Dash"],   new Vector3(550, 150));
        var attack = AddState(sm, "Attack", clips["Attack"], new Vector3(300, -150));
        sm.defaultState = idle;

        // chão: parado <-> andando
        Instant(idle, jump).AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        Instant(idle, walk).AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        Instant(walk, jump).AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        Instant(walk, idle).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        // pulo / queda
        Instant(jump, idle).AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
        // dash (de qualquer estado)
        AnyState(sm, dash).AddCondition(AnimatorConditionMode.If, 0, "IsDashing");
        var dashToJump = Instant(dash, jump);
        dashToJump.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDashing");
        dashToJump.AddCondition(AnimatorConditionMode.IfNot, 0, "IsGrounded");
        var dashToIdle = Instant(dash, idle);
        dashToIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "IsDashing");
        dashToIdle.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded");
        // ataque (de qualquer estado), volta para Idle quando termina
        AnyState(sm, attack).AddCondition(AnimatorConditionMode.If, 0, "Attack");
        var attackEnd = attack.AddTransition(idle);
        attackEnd.hasExitTime = true;
        attackEnd.exitTime = 1f;
        attackEnd.hasFixedDuration = true;
        attackEnd.duration = 0f;

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        // 4) Liga tudo no Player da cena
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player == null && File.Exists(ScenePath))
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(ScenePath);
                player = Object.FindFirstObjectByType<PlayerController>();
            }
        }
        if (player == null)
        {
            Debug.LogWarning("[Protagonista] Animações criadas, mas não achei o Player na cena. " +
                             "Arraste " + ControllerPath + " para o Player manualmente.");
            return;
        }

        var go = player.gameObject;
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = Undo.AddComponent<SpriteRenderer>(go);
        Undo.RecordObject(sr, "Protagonista sprite");
        sr.sprite = LoadSprites(ArtRoot + "/idle").FirstOrDefault();
        sr.flipX = true; // os desenhos olham para a esquerda; o script considera escala +1 = olhando para a direita
        sr.drawMode = SpriteDrawMode.Simple;

        var anim = go.GetComponent<Animator>();
        if (anim == null) anim = Undo.AddComponent<Animator>(go);
        Undo.RecordObject(anim, "Protagonista animator");
        anim.runtimeAnimatorController = ctrl;
        anim.applyRootMotion = false;

        EditorUtility.SetDirty(sr);
        EditorUtility.SetDirty(anim);
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveScene(go.scene);

        Selection.activeGameObject = go;
        Debug.Log("[Protagonista] Sprites e animações configurados no " + go.name + ".");
        EditorUtility.DisplayDialog("Protagonista",
            "Sprites e animações configurados no " + go.name + " e cena salva.\n\nAperte Play para testar.", "OK");
    }

    static List<Sprite> LoadSprites(string folder)
    {
        return AssetDatabase.FindAssets("t:Sprite", new[] { folder })
            .Select(g => AssetDatabase.GUIDToAssetPath(g))
            .Distinct()
            .OrderBy(p => p, System.StringComparer.OrdinalIgnoreCase)
            .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p))
            .Where(s => s != null)
            .ToList();
    }

    static AnimatorState AddState(AnimatorStateMachine sm, string name, Motion motion, Vector3 pos)
    {
        var st = sm.AddState(name, pos);
        st.motion = motion;
        st.writeDefaultValues = true;
        return st;
    }

    static AnimatorStateTransition Instant(AnimatorState from, AnimatorState to)
    {
        var t = from.AddTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = 0f;
        return t;
    }

    static AnimatorStateTransition AnyState(AnimatorStateMachine sm, AnimatorState to)
    {
        var t = sm.AddAnyStateTransition(to);
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = 0f;
        t.canTransitionToSelf = false;
        return t;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
