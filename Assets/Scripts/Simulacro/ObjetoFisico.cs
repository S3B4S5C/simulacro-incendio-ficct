using UnityEngine;

// Un objeto suelto con física (silla, basurero, caja). El jugador lo empuja al caminar,
// el chorro del extintor y las explosiones lo mueven, y con E se puede levantar y lanzar.
// Al chocar fuerte suena un golpe.
[RequireComponent(typeof(Rigidbody))]
public class ObjetoFisico : Interactuable
{
    [SerializeField] string nombreObjeto = "el objeto";
    [SerializeField] float masaMaximaParaLevantar = 30f;
    [SerializeField] AudioSource fuenteGolpe;
    [SerializeField] AudioClip sonidoGolpe;

    Rigidbody cuerpo;
    float proximoGolpe;

    public Rigidbody Cuerpo => cuerpo;
    public bool Sostenido { get; set; }

    public override string TextoAccion => $"Levantar {nombreObjeto}";
    public override bool PuedeInteractuar => !Sostenido && cuerpo.mass <= masaMaximaParaLevantar;

    void Awake()
    {
        cuerpo = GetComponent<Rigidbody>();
    }

    public override void Interactuar(InteraccionJugador jugador)
    {
        AgarrarObjetos manos = jugador.GetComponent<AgarrarObjetos>();
        if (manos != null)
        {
            manos.Agarrar(this);
        }
    }

    void OnCollisionEnter(Collision choque)
    {
        float fuerza = choque.relativeVelocity.magnitude;
        if (fuerza < 1.5f || Time.time < proximoGolpe || fuenteGolpe == null || sonidoGolpe == null)
        {
            return;
        }
        proximoGolpe = Time.time + 0.15f;
        fuenteGolpe.pitch = Random.Range(0.8f, 1.2f);
        fuenteGolpe.PlayOneShot(sonidoGolpe, Mathf.Clamp01(fuerza / 7f));
    }
}
