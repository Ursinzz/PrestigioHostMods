using System;
using System.Text.RegularExpressions;

namespace MenuMods.Core;

/// <summary>
/// Lê em voz alta, só no SEU computador (ninguém mais ouve). Usa a voz do Windows.
/// Se o jogo não estiver rodando no Windows, ou a voz não existir, simplesmente não fala
/// (o resto do mod continua funcionando normalmente).
/// </summary>
internal static class VerityVoz
{
    private static System.Speech.Synthesis.SpeechSynthesizer _voz;
    private static bool _tentouCriar;
    private static bool _disponivel;

    private static void Preparar()
    {
        if (_tentouCriar) return;
        _tentouCriar = true;
        try
        {
            _voz = new System.Speech.Synthesis.SpeechSynthesizer();
            _voz.SetOutputToDefaultAudioDevice();
            _disponivel = true;
        }
        catch (Exception e)
        {
            _disponivel = false;
            Plugin.Logger.LogWarning("Verity (voz indisponível, seguindo sem falar): " + e.Message);
        }
    }

    public static void Falar(string texto)
    {
        Preparar();
        if (!_disponivel || string.IsNullOrWhiteSpace(texto)) return;

        try
        {
            string limpo = Regex.Replace(texto, @"[^\w\sÀ-ÿ.,!?]", " ");   // tira emojis/símbolos antes de falar
            _voz.SpeakAsyncCancelAll();
            _voz.SpeakAsync(limpo);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Verity (erro ao falar): " + e.Message);
        }
    }
}
