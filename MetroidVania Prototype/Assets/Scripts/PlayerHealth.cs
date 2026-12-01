using System;
using System.Collections;
using UnityEngine;

// Vida da protagonista: perde 1 ponto ao encostar em um inimigo.
// Ao chegar a 0, volta para o ponto onde começou a fase com a vida cheia.
public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 5;
    [Tooltip("Tempo (segundos) sem levar dano depois de ser acertada.")]
    [SerializeField] private float invincibilityTime = 1f;
    [SerializeField] private float blinkInterval = 0.1f;

    public int MaxHealth => maxHealth;
    public int Health { get; private set; }

    // (vida atual, vida anterior)
    public event Action<int, int> HealthChanged;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private Vector3 startPosition;
    private bool invincible;
    private Coroutine invincibilityRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponentInChildren<SpriteRenderer>();
        Health = maxHealth;
    }

    private void Start()
    {
        startPosition = transform.position; // começo da fase
    }

    private void OnCollisionEnter2D(Collision2D collision) => CheckEnemy(collision.collider);
    private void OnCollisionStay2D(Collision2D collision) => CheckEnemy(collision.collider);
    private void OnTriggerEnter2D(Collider2D other) => CheckEnemy(other);
    private void OnTriggerStay2D(Collider2D other) => CheckEnemy(other);

    private void CheckEnemy(Collider2D other)
    {
        if (other.GetComponentInParent<Enemy>() != null) TakeDamage(1);
    }

    public void TakeDamage(int amount)
    {
        if (invincible || Health <= 0) return;

        int previous = Health;
        Health = Mathf.Max(0, Health - amount);
        HealthChanged?.Invoke(Health, previous);

        if (Health == 0) Respawn();
        StartInvincibility();
    }

    private void Respawn()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = startPosition;
        }
        transform.position = startPosition;

        int previous = Health;
        Health = maxHealth;
        HealthChanged?.Invoke(Health, previous);
    }

    private void StartInvincibility()
    {
        if (invincibilityRoutine != null) StopCoroutine(invincibilityRoutine);
        invincibilityRoutine = StartCoroutine(Invincibility());
    }

    private IEnumerator Invincibility()
    {
        invincible = true;
        float t = 0f;
        while (t < invincibilityTime)
        {
            if (sr != null) sr.enabled = !sr.enabled; // pisca
            yield return new WaitForSeconds(blinkInterval);
            t += blinkInterval;
        }
        if (sr != null) sr.enabled = true;
        invincible = false;
        invincibilityRoutine = null;
    }
}
