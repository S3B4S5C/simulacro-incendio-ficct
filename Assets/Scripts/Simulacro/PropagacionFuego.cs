using System;
using System.Collections;
using UnityEngine;

// El incendio empieza en el laboratorio y, con una corrutina, va apareciendo en zonas nuevas
// según una línea de tiempo. Cada fuego, además, crece solo con su propio temporizador.
public class PropagacionFuego : MonoBehaviour
{
    [SerializeField] float segundosHastaElIncendio = 15f;
    [SerializeField] PuertaCortafuego puertaLaboratorio;
    [SerializeField] EtapaPropagacion[] etapas;

    public bool IncendioIniciado { get; private set; }
    public float SegundosDeIncendio => IncendioIniciado ? Time.time - inicio : 0f;

    public static event Action IncendioComenzo;

    float inicio;

    void Start()
    {
        StartCoroutine(Propagar());
    }

    IEnumerator Propagar()
    {
        yield return new WaitForSeconds(segundosHastaElIncendio);
        IncendioIniciado = true;
        inicio = Time.time;
        HUDSimulacro.Mensaje("Se detectó humo en el Laboratorio (piso 2). ¡Busca un pulsador de alarma!", 6f);
        IncendioComenzo?.Invoke();

        // Las etapas están ordenadas por segundo: se espera lo que falta hasta cada una.
        foreach (EtapaPropagacion etapa in etapas)
        {
            float espera = inicio + etapa.segundo - Time.time;
            if (espera > 0f)
            {
                yield return new WaitForSeconds(espera);
            }

            bool frenada = etapa.frenadaPorPuerta && puertaLaboratorio != null && puertaLaboratorio.Cerrada;
            if (etapa.humo != null)
            {
                etapa.humo.Activar();
            }
            if (etapa.fuego != null && !frenada)
            {
                etapa.fuego.Encender();
            }
        }
    }
}
