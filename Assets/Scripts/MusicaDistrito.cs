using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class MusicaDistrito : MonoBehaviour
{
    private readonly HashSet<string> reproducidas = new HashSet<string>();
    private readonly HashSet<string> fallidas = new HashSet<string>();
    private List<CancionRitmo> repertorio;
    private AudioSource salida;
    private AudioClip clipLocal;
    private Coroutine reproduccion;
    private string ultima;
    private bool pausada;

    private void Awake()
    {
        salida = gameObject.AddComponent<AudioSource>();
        salida.playOnAwake = false;
        salida.spatialBlend = 0f;
        salida.volume = 0.26f;
    }

    internal void ActualizarRepertorio(List<CancionRitmo> canciones)
    {
        repertorio = canciones;
        fallidas.Clear();
        if (salida != null && salida.clip != null && !repertorio.Exists(pista => pista.id == ultima))
            LiberarPista();

        if (reproduccion == null && isActiveAndEnabled && repertorio.Count > 0)
            reproduccion = StartCoroutine(Reproducir());
    }

    internal void Pausar()
    {
        pausada = true;
        salida.Pause();
    }

    internal void Continuar()
    {
        pausada = false;
        salida.UnPause();
    }

    private IEnumerator Reproducir()
    {
        yield return null;
        while (true)
        {
            while (pausada)
                yield return null;

            CancionRitmo pista = SiguientePista();
            if (pista == null)
                break;

            AudioClip clip = null;
            yield return BancoRitmo.AbrirPista(pista, (cargado, error) =>
            {
                clip = cargado;
                if (pista.EsLocal)
                    clipLocal = cargado;
            }, fondo: true);

            if (clip == null || clip.samples <= 0 || clip.loadState == AudioDataLoadState.Failed)
            {
                fallidas.Add(pista.id);
                LiberarPista();
                continue;
            }

            while (pausada)
                yield return null;

            if (!repertorio.Exists(disponible => disponible.id == pista.id))
            {
                LiberarPista();
                continue;
            }

            ultima = pista.id;
            reproducidas.Add(ultima);
            salida.clip = clip;
            salida.Play();
            yield return null;
            while (pausada || salida.isPlaying)
                yield return null;

            LiberarPista();
        }
        reproduccion = null;
    }

    private CancionRitmo SiguientePista()
    {
        var candidatas = repertorio.FindAll(pista => !fallidas.Contains(pista.id)
            && !reproducidas.Contains(pista.id));
        if (candidatas.Count == 0)
        {
            reproducidas.Clear();
            candidatas = repertorio.FindAll(pista => !fallidas.Contains(pista.id));
        }
        if (candidatas.Count > 1)
            candidatas.RemoveAll(pista => pista.id == ultima);

        return candidatas.Count > 0 ? candidatas[Random.Range(0, candidatas.Count)] : null;
    }

    private void LiberarPista()
    {
        if (salida != null)
        {
            salida.Stop();
            salida.clip = null;
        }
        if (clipLocal != null)
        {
            Destroy(clipLocal);
            clipLocal = null;
        }
    }

    private void OnEnable()
    {
        if (repertorio != null)
            ActualizarRepertorio(repertorio);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        reproduccion = null;
        LiberarPista();
    }
}
