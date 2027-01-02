using TMPro;
using UnityEngine;

/// <summary>
/// Texto fixo do cenário ou da tela que cita teclas (ex.: a placa de comandos): mostra sempre a tecla atual.
/// Escreva o texto em "modelo" com os marcadores do Controles.Preencher, como {SACAR} e {ESQUIVAR}.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class TextoDosControles : MonoBehaviour
{
    [TextArea(4, 20)] public string modelo;

    void OnEnable()
    {
        Controles.AoMudar += Atualizar;
        Atualizar();
    }

    void OnDisable() => Controles.AoMudar -= Atualizar;

    private void Atualizar() => GetComponent<TMP_Text>().text = Controles.Preencher(modelo);
}
