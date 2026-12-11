using UnityEngine;

// Misión: salvar a las personas atrapadas o heridas (llevarlas al punto de encuentro).
public class MisionRescate : Mision
{
    PersonaNPC[] atrapadas;

    void Start()
    {
        atrapadas = System.Array.FindAll(
            FindObjectsByType<PersonaNPC>(),
            persona => persona.Perfil == PerfilPersona.Atrapada);
    }

    public int Total => atrapadas != null ? atrapadas.Length : 0;

    public int Rescatadas
    {
        get
        {
            int cuenta = 0;
            if (atrapadas != null)
            {
                foreach (PersonaNPC persona in atrapadas)
                {
                    if (persona.FueRescatada) cuenta++;
                }
            }
            return cuenta;
        }
    }

    public override string Titulo => "Rescatar a las personas atrapadas (E)";
    public override bool Cumplida => Total > 0 && Rescatadas == Total;
    public override string Progreso => $"{Rescatadas}/{Total}";
}
