using System;
using System.Collections.Generic;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>Card do menu para o Visão-X.</summary>
public class ModVisaoX : IMod
{
    public string Id => "visao-x";
    public string Nome => "Visão-X";
    public string Descricao => "Adiciona um botão MAPA-X na partida: um radar próprio (não é o mapa oficial) com um ponto colorido na posição de cada jogador, pela cor de verdade dele.";
    public string Autor => "Ursinzz";
    public string Icone => null;
    public bool Disponivel => true;

    public void Definir(bool ligado) => VisaoX.Ativo = ligado;
}

/// <summary>
/// Lógica do Visão-X: calcula as posições dos jogadores e guarda os limites do mapa (min/max)
/// observados, para desenhar um radar que se adapta a qualquer mapa sem precisar de coordenadas
/// fixas de cada cenário (que mudam de mapa para mapa).
/// </summary>
internal static class VisaoX
{
    public static bool Ativo;

    private static Vector2 _min = new Vector2(float.MaxValue, float.MaxValue);
    private static Vector2 _max = new Vector2(float.MinValue, float.MinValue);
    private static bool _temLimites;

    public struct Ponto
    {
        public string Nome;
        public Color Cor;
        public Vector2 PosicaoRelativa;   // 0..1 dentro do radar
        public bool Vivo;
    }

    /// <summary>Lê as posições de todos os jogadores e devolve pontos já normalizados para o radar.</summary>
    public static List<Ponto> ColetarPontos()
    {
        var pontos = new List<Ponto>();
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return pontos;

            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                var p = info?.Object;
                if (p == null || info.IsDead || info.Disconnected) continue;
                Vector2 pos = p.GetTruePosition();
                _min = Vector2.Min(_min, pos);
                _max = Vector2.Max(_max, pos);
                _temLimites = true;
            }
            if (!_temLimites) return pontos;

            Vector2 tamanho = _max - _min;
            if (tamanho.x < 1f) tamanho.x = 1f;
            if (tamanho.y < 1f) tamanho.y = 1f;

            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                var p = info?.Object;
                if (p == null || info.Disconnected) continue;

                Color cor = Color.gray;
                try
                {
                    int idx = info.DefaultOutfit.ColorId;
                    if (idx >= 0 && idx < Palette.PlayerColors.Length) cor = Palette.PlayerColors[idx];
                }
                catch { }

                Vector2 posRelativa = new Vector2(0.5f, 0.5f);
                if (!info.IsDead)
                {
                    Vector2 pos = p.GetTruePosition();
                    posRelativa = new Vector2(
                        Mathf.Clamp01((pos.x - _min.x) / tamanho.x),
                        Mathf.Clamp01((pos.y - _min.y) / tamanho.y));
                }

                pontos.Add(new Ponto
                {
                    Nome = info.PlayerName,
                    Cor = cor,
                    PosicaoRelativa = posRelativa,
                    Vivo = !info.IsDead
                });
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Visão-X (coletar): " + e.Message);
        }
        return pontos;
    }

    /// <summary>Chamado quando uma rodada nova começa, para o radar recalibrar os limites do zero.</summary>
    public static void ReiniciarLimites()
    {
        _min = new Vector2(float.MaxValue, float.MaxValue);
        _max = new Vector2(float.MinValue, float.MinValue);
        _temLimites = false;
    }
}
