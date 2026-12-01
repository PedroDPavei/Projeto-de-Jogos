using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Cria o prefab do inimigo (Assets/Prefabs/Enemy.prefab) e troca os clones que eram só o desenho
// ("Visual (1)", "Visual (2)"...) por inimigos completos na mesma posição.
// Roda sozinho uma vez; para rodar de novo: Tools > Inimigo e Vida > Consertar clones do inimigo.
[InitializeOnLoad]
public static class ConsertarClonesInimigo
{
    const string PrefabFolder = "Assets/Prefabs";
    const string PrefabPath = PrefabFolder + "/Enemy.prefab";
    const string EnemySpritePath = "Assets/Art/Inimigo/inimigo_1.png";

    static string DoneKey => "ConsertarClonesInimigo_Done_" + Application.dataPath;
    static double startTime;

    static ConsertarClonesInimigo()
    {
        if (EditorPrefs.GetBool(DoneKey, false)) return;
        startTime = EditorApplication.timeSinceStartup;
        EditorApplication.delayCall += TryAutoRun;
    }

    static void TryAutoRun()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.timeSinceStartup - startTime < 60)
                EditorApplication.delayCall += TryAutoRun;
            return;
        }
        if (Run(true)) EditorPrefs.SetBool(DoneKey, true);
    }

    [MenuItem("Tools/Inimigo e Vida/Consertar clones do inimigo")]
    static void RunFromMenu() { if (Run(false)) EditorPrefs.SetBool(DoneKey, true); }

    static bool Run(bool auto)
    {
        var enemySprite = AssetDatabase.LoadAssetAtPath<Sprite>(EnemySpritePath);

        // Inimigo original (completo) que serve de modelo
        Follow template = null;
        foreach (var f in Object.FindObjectsByType<Follow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (template == null) template = f;
            if (!PrefabUtility.IsPartOfPrefabInstance(f.gameObject)) { template = f; break; }
        }
        if (template == null)
        {
            if (!auto) EditorUtility.DisplayDialog("Consertar clones", "Não achei nenhum inimigo completo na cena aberta.", "OK");
            return false;
        }

        // 1) Prefab do inimigo
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets", "Prefabs");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            if (PrefabUtility.IsPartOfPrefabInstance(template.gameObject))
                prefab = PrefabUtility.GetCorrespondingObjectFromSource(template.gameObject);
            else
                prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(template.gameObject, PrefabPath, InteractionMode.UserAction);
        }
        if (prefab == null)
        {
            Debug.LogError("[Consertar clones] Não consegui criar o prefab do inimigo.");
            return false;
        }

        // 2) Clones que são só o desenho: objetos soltos com o sprite do inimigo e sem script de inimigo
        var orphans = new List<SpriteRenderer>();
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.sprite == null || sr.sprite != enemySprite) continue;
            if (sr.GetComponentInParent<Enemy>(true) != null) continue; // já faz parte de um inimigo
            orphans.Add(sr);
        }

        int n = 0;
        foreach (var sr in orphans)
        {
            var old = sr.gameObject;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.scene);
            Undo.RegisterCreatedObjectUndo(inst, "Inimigo");
            inst.transform.SetParent(old.transform.parent, false);
            inst.transform.position = old.transform.position;
            inst.name = "Enemy (" + (++n) + ")";
            inst.SetActive(true);
            Undo.DestroyObjectImmediate(old);
        }

        var scene = template.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();

        string msg = n > 0
            ? n + " clones viraram inimigos completos e a cena foi salva.\n\nPara colocar mais inimigos, arraste Assets/Prefabs/Enemy para a cena (ou duplique um objeto \"Enemy\" inteiro com Ctrl+D)."
            : "Nenhum clone solto encontrado. O prefab do inimigo está em Assets/Prefabs/Enemy.";
        Debug.Log("[Consertar clones] " + msg);
        EditorUtility.DisplayDialog("Consertar clones do inimigo", msg, "OK");
        return true;
    }
}
