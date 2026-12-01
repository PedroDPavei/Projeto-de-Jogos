using UnityEngine;

public class Follow : Enemy
{
    [Header("Detecção do jogador")]
    [Tooltip("Distância em que o inimigo percebe o jogador e começa a seguir.")]
    [SerializeField] private float detectionRange = 8f;
    [Tooltip("Distância em que o inimigo desiste de seguir (maior que a de detecção, para não ficar liga/desliga na borda).")]
    [SerializeField] private float loseRange = 12f;

    [Header("Bordas de plataforma")]
    [Tooltip("Camadas consideradas chão (a mesma usada no Player: Ground).")]
    [SerializeField] private LayerMask whatIsGround = 1 << 3;
    [Tooltip("Até que profundidade abaixo dos pés ainda conta como chão à frente.")]
    [SerializeField] private float edgeCheckDistance = 0.5f;

    private Collider2D col;
    private bool chasing = false;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        rb.gravityScale = 12f;
    }

    protected override void Awake()
    {
        base.Awake();
        col = GetComponent<Collider2D>();
    }

    // Update is called once per frame
    protected override void Update()
    {
        base.Update();
        if (isRecoiling) return;

        PlayerController target = PlayerController.Instance;
        if (target == null) return;

        // Só começa a seguir quando o jogador chega perto, e só para quando ele se afasta bastante
        float distance = Vector2.Distance(transform.position, target.transform.position);
        if (!chasing && distance <= detectionRange) chasing = true;
        else if (chasing && distance > loseRange) chasing = false;

        if (!chasing) return;

        float dx = target.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) < 0.05f) return; // já está embaixo/em cima do jogador

        float dir = Mathf.Sign(dx);
        float step = speed * Time.deltaTime;

        // Não anda se o próximo passo for cair da plataforma
        if (!HasGroundAhead(dir, step)) return;

        transform.position = Vector2.MoveTowards(
            transform.position,
            new Vector2(target.transform.position.x, transform.position.y),
            step);
    }

    // Lança um raio para baixo logo à frente dos pés do inimigo, na direção em que ele vai andar
    private bool HasGroundAhead(float dir, float step)
    {
        if (col == null) return true;
        Bounds b = col.bounds;
        float frontX = dir > 0 ? b.max.x : b.min.x;
        Vector2 origin = new Vector2(frontX + dir * (step + 0.05f), b.min.y + 0.05f);
        return Physics2D.Raycast(origin, Vector2.down, edgeCheckDistance + 0.05f, whatIsGround).collider != null;
    }

    public override void EnemyHit(float _damageDone, Vector2 _hitDirection, float _hitForce)
    {
        base.EnemyHit( _damageDone,  _hitDirection,  _hitForce);
    }

    // Mostra os raios de detecção na cena quando o inimigo está selecionado
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireSphere(transform.position, loseRange);
    }

    private void OnValidate()
    {
        if (loseRange < detectionRange) loseRange = detectionRange;
    }
}
