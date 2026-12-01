using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Barra de vida: luas azuis = vida cheia, sóis = vida vazia.
// Quando a protagonista perde vida, o sol daquele espaço brilha rapidinho antes de ficar parado.
public class HealthBar : MonoBehaviour
{
    public PlayerHealth player;
    public Image[] icons;              // da esquerda para a direita
    public Sprite fullSprite;          // lua azul
    public Sprite emptySprite;         // sol
    public Sprite[] loseFrames;        // sol brilhando (animação ao perder vida)
    public float loseFrameTime = 0.08f;
    public int loseLoops = 2;

    private void Start()
    {
        if (player == null) player = FindFirstObjectByType<PlayerHealth>();
        if (player == null) return;
        player.HealthChanged += OnHealthChanged;
        Refresh(player.Health);
    }

    private void OnDestroy()
    {
        if (player != null) player.HealthChanged -= OnHealthChanged;
    }

    private void OnHealthChanged(int current, int previous)
    {
        StopAllCoroutines();
        Refresh(current);
        for (int i = current; i < previous && i < icons.Length; i++)
            StartCoroutine(PlayLose(icons[i]));
    }

    private void Refresh(int health)
    {
        for (int i = 0; i < icons.Length; i++)
            if (icons[i] != null) icons[i].sprite = i < health ? fullSprite : emptySprite;
    }

    private IEnumerator PlayLose(Image icon)
    {
        if (icon == null || loseFrames == null || loseFrames.Length == 0) yield break;
        for (int loop = 0; loop < loseLoops; loop++)
        {
            foreach (var frame in loseFrames)
            {
                icon.sprite = frame;
                yield return new WaitForSeconds(loseFrameTime);
            }
        }
        icon.sprite = emptySprite;
    }
}
