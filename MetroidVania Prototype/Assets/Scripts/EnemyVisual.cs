using UnityEngine;

// Faz o sprite do inimigo flutuar (subir e descer) enquanto ele se move,
// e vira o sprite para o lado em que ele está andando.
// O sprite fica num objeto filho ("Visual"), então o colisor e a física não balançam.
public class EnemyVisual : MonoBehaviour
{
    public Transform visual;
    [Tooltip("Altura máxima da flutuação.")]
    public float floatHeight = 0.2f;
    [Tooltip("Velocidade da flutuação.")]
    public float floatSpeed = 7f;
    [Tooltip("Marque se o desenho original olha para a esquerda.")]
    public bool spriteFacesLeft = true;

    private SpriteRenderer sr;
    private Vector3 baseLocalPosition;
    private float lastX;
    private float phase;
    private float offset;

    private void Awake()
    {
        if (visual == null && transform.childCount > 0) visual = transform.GetChild(0);
        if (visual == null) { enabled = false; return; }
        sr = visual.GetComponent<SpriteRenderer>();
        baseLocalPosition = visual.localPosition;
        lastX = transform.position.x;
    }

    private void LateUpdate()
    {
        float dx = transform.position.x - lastX;
        lastX = transform.position.x;
        bool moving = Mathf.Abs(dx) > 0.0001f;

        if (moving)
        {
            phase += Time.deltaTime * floatSpeed;
            offset = (1f - Mathf.Cos(phase)) * 0.5f * floatHeight; // começa em 0, sobe e desce suave
            if (sr != null) sr.flipX = spriteFacesLeft ? dx > 0 : dx < 0;
        }
        else
        {
            // parado: desce de volta com calma
            offset = Mathf.MoveTowards(offset, 0f, floatHeight * 3f * Time.deltaTime);
            if (offset == 0f) phase = 0f;
        }

        visual.localPosition = baseLocalPosition + Vector3.up * offset;
    }
}
