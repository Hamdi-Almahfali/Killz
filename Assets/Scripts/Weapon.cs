using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Weapon : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Transform muzzle;

    [Header("Shooting")]
    [SerializeField] private float damage = 25f;
    [SerializeField] private float shotsPerSecond = 3f;
    [SerializeField] private float range = 200f;

    [Header("Charged shot (right click)")]
    [SerializeField] private float chargedDamage = 90f;
    [SerializeField] private float chargeTime = 1f;
    [SerializeField] private float chargeShake = 0.008f;

    [Header("Recoil")]
    [SerializeField] private float kickBack = 0.12f;
    [SerializeField] private float kickUp = 10f;          // degrees
    [SerializeField] private float recoilReturn = 12f;

    [Header("Effects (all optional)")]
    [SerializeField] private Material tracerMaterial;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip shotSound;

    public event Action Hit;              // fired once per shot that damages something
    public float Charge { get; private set; } // 0 to 1

    private Vector3 restPosition;
    private Quaternion restRotation;
    private float nextShotTime;
    private float recoil; // 1 right after firing, fades to 0

    private void Awake()
    {
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;

        bool locked = mouse != null && Cursor.lockState == CursorLockMode.Locked;

        if (locked && mouse.rightButton.isPressed)
        {
            Charge = Mathf.Min(Charge + Time.deltaTime / chargeTime, 1f);
        }
        else
        {
            // Releasing at full charge fires; releasing early cancels
            if (locked && Charge >= 1f) Shoot(chargedDamage, true, 0.15f, 2f);
            Charge = 0f;
        }

        if (locked && Charge <= 0f && mouse.leftButton.isPressed && Time.time >= nextShotTime)
        {
            Shoot(damage, false, 0.04f, 1f);
        }

        recoil = Mathf.Lerp(recoil, 0f, 1f - Mathf.Exp(-recoilReturn * Time.deltaTime));
        transform.localPosition = restPosition + Vector3.back * (kickBack * recoil)
            + UnityEngine.Random.insideUnitSphere * (chargeShake * Charge);
        transform.localRotation = Quaternion.Euler(-kickUp * recoil, 0f, 0f) * restRotation;
    }

    private void Shoot(float shotDamage, bool pierce, float tracerWidth, float recoilAmount)
    {
        nextShotTime = Time.time + 1f / shotsPerSecond;
        recoil = recoilAmount;

        // Aim from the centre of the screen, not from the gun barrel
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        Vector3 end = ray.GetPoint(range);

        RaycastHit[] hits = Physics.RaycastAll(ray, range, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        var damaged = new HashSet<IDamageable>(); // never hit one target twice per shot

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.GetComponentInParent<PlayerMotor>() != null) continue; // ourselves

            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null && damaged.Add(target)) target.TakeDamage(shotDamage);

            // Walls always stop the shot; targets only stop a normal shot
            if (target == null || !pierce)
            {
                end = hit.point;
                break;
            }
        }

        if (damaged.Count > 0) Hit?.Invoke();

        if (muzzleFlash != null) muzzleFlash.Play();
        if (audioSource != null && shotSound != null) audioSource.PlayOneShot(shotSound);
        if (tracerMaterial != null) SpawnTracer(end, tracerWidth);
    }

    private void SpawnTracer(Vector3 end, float width)
    {
        var tracer = new GameObject("Tracer").AddComponent<LineRenderer>();
        tracer.material = tracerMaterial;
        tracer.startWidth = width;
        tracer.endWidth = width * 0.25f;
        tracer.SetPosition(0, muzzle.position);
        tracer.SetPosition(1, end);
        Destroy(tracer.material, 0.05f);
        Destroy(tracer.gameObject, 0.05f);
    }
}
