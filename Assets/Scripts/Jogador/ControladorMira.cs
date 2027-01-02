using UnityEngine;

public class ControladorMira : MonoBehaviour
{
    [Header("Referências")]
    [Tooltip("Arraste aqui o objeto Mira de dentro do Canvas")]
    public GameObject imagemMira;

    private EquiparArma scriptEquipar;
    private bool miraVisivel;

    void Start()
    {
        scriptEquipar = GetComponent<EquiparArma>();
        AtualizarVisibilidade(false);
    }

    void Update()
    {
        VerificarEstadoArma();
    }

    // Mostra a mira central só enquanto o jogador está mirando
    private void VerificarEstadoArma()
    {
        bool mirandoAgora = scriptEquipar != null && scriptEquipar.EstaMirando;

        if (mirandoAgora != miraVisivel)
        {
            miraVisivel = mirandoAgora;
            AtualizarVisibilidade(miraVisivel);
        }
    }

    private void AtualizarVisibilidade(bool ativar)
    {
        if (imagemMira != null)
        {
            imagemMira.SetActive(ativar);
        }
    }
}
