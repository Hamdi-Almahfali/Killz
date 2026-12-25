using System;
using System.Collections;
using UnityEngine;

public class Health : MonoBehaviour, IDamageable
{
    [SerializeField] private float maxHealth = 50f;

    public event Action Died;

    private float current;
    private Renderer body;
    private Color baseColor;

    private void Awake()
    {
        current = maxHealth;
        body = GetComponentInChildren<Renderer>();
        if (body != null) baseColor = body.material.color;
    }

    public void TakeDamage(float amount)
    {
        if (current <= 0f) return;

        current -= amount;
        if (current <= 0f)
        {
            Died?.Invoke();
            Destroy(gameObject);
            return;
        }

        if (body != null)
        {
            StopAllCoroutines();
            StartCoroutine(Flash());
        }
    }

    private IEnumerator Flash()
    {
        body.material.color = Color.red;
        yield return new WaitForSeconds(0.08f);
        body.material.color = baseColor;
    }
}
