using UnityEngine;

// La gran columna de humo negro que sale del edificio cuando empieza el incendio.
// Se ve desde el patio y crece con el tiempo.
public class ColumnaHumo : MonoBehaviour
{
    [SerializeField] ParticleSystem particulas;
    [SerializeField] float emisionMinima = 1f;
    [SerializeField] float emisionMaxima = 7f;
    [SerializeField] float segundosHastaMaximo = 120f;

    bool activa;
    float segundos;

    void OnEnable()
    {
        PropagacionFuego.IncendioComenzo += Activar;
    }

    void OnDisable()
    {
        PropagacionFuego.IncendioComenzo -= Activar;
    }

    void Activar()
    {
        activa = true;
        particulas.Play();
    }

    void Update()
    {
        if (!activa)
        {
            return;
        }
        segundos += Time.deltaTime;
        ParticleSystem.EmissionModule emision = particulas.emission;
        emision.rateOverTime = Mathf.Lerp(emisionMinima, emisionMaxima, segundos / segundosHastaMaximo);
    }
}
