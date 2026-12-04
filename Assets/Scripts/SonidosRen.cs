using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public sealed class SonidosRen : MonoBehaviour
{
    [SerializeField] private AudioClip[] pasos = new AudioClip[4];
    [SerializeField] private AudioClip bache;
    [SerializeField] private AudioClip recarga;
    [SerializeField] private AudioClip paquete;
    [SerializeField] private AudioClip entrega;
    [SerializeField] private AudioClip alertaRival;

    private AudioSource fuente;
    private RemMovimiento movimiento;
    private CharacterController controlador;
    private int indicePaso;
    private float siguientePaso;

    private void Awake()
    {
        fuente = GetComponent<AudioSource>();
        movimiento = GetComponentInParent<RemMovimiento>();
        controlador = GetComponentInParent<CharacterController>();
    }

    public void ReproducirPaso()
    {
        if (movimiento == null || !movimiento.isActiveAndEnabled
            || controlador == null || !controlador.enabled || !controlador.isGrounded
            || pasos.Length == 0 || Time.time < siguientePaso)
        {
            return;
        }

        Vector3 avance = controlador.velocity;
        avance.y = 0f;
        if (avance.sqrMagnitude < 0.01f)
            return;

        Reproducir(pasos[indicePaso]);
        indicePaso = (indicePaso + 1) % pasos.Length;
        siguientePaso = Time.time + 0.12f;
    }

    internal void SonarBache() => Reproducir(bache);
    internal void SonarRecarga() => Reproducir(recarga);
    internal void SonarPaquete() => Reproducir(paquete);
    internal void SonarEntrega() => Reproducir(entrega);
    internal void SonarAlertaRival() => Reproducir(alertaRival);

    private void Reproducir(AudioClip clip)
    {
        if (isActiveAndEnabled && fuente != null && fuente.enabled && clip != null)
            fuente.PlayOneShot(clip);
    }
}