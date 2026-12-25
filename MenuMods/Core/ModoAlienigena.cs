using System;
using System.Collections.Generic;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>Card do menu para o Modo Alienígena. A lógica de verdade fica em AlienInfeccao.</summary>
public class ModoAlienigena : IMod
{
    public string Id => "modo-alienigena";
    public string Nome => "Modo Alienígena: Infecção";
    public string Descricao => "Um jogador vira Alien Rei. Depois de 15s, ele tem 2 minutos para infectar todos por perto. Se 1 sobreviver sem ser infectado, os tripulantes ganham.";
    public string Autor => "Ursinzz";
    public string Icone => "alienigena";
    public bool Disponivel => true;

    public void Definir(bool ligado) => AlienInfeccao.Ativo = ligado;
}

/// <summary>
/// Lógica do modo (só roda no host). Ninguém morre de verdade: "infectar" é só mudar a cor
/// do jogador (RPC normal do jogo, visto por todo mundo, com ou sem o mod) e marcar que ele
/// também pode infectar os outros por perto.
/// </summary>
internal static class AlienInfeccao
{
    public static bool Ativo;

    private const float SegundosParaAcordar = 15f;
    private const float SegundosDeCaca = 120f;
    private const float DistanciaParaInfectar = 1.4f;
    private const float SegundosGrudadoParaInfectar = 1.0f;

    // Cor usada para marcar quem está infectado (vermelho forte).
    private static readonly Color CorAlien = new Color(0.85f, 0.08f, 0.08f, 1f);

    private enum Fase { Esperando, Dormindo, Cacando, Terminado }
    private static Fase _fase = Fase.Esperando;

    private static float _horaAcordar;
    private static float _horaFim;
    private static readonly HashSet<byte> _infectados = new();
    private static readonly Dictionary<byte, float> _pertoDesde = new();
    private static bool _mapaEstavaCarregado;

    /// <summary>Chamado uma vez por frame pelo menu, só quando o host está numa sala.</summary>
    public static void Processar()
    {
        if (!Ativo) { _fase = Fase.Esperando; return; }

        var cliente = AmongUsClient.Instance;
        if (cliente == null || !cliente.AmHost) return;

        bool mapaCarregado = ShipStatus.Instance != null;

        // Detecta o início de uma rodada (o mapa acabou de carregar).
        if (mapaCarregado && !_mapaEstavaCarregado)
        {
            IniciarRodada();
        }
        _mapaEstavaCarregado = mapaCarregado;

        if (!mapaCarregado) { _fase = Fase.Esperando; return; }

        switch (_fase)
        {
            case Fase.Dormindo:
                if (Time.time >= _horaAcordar) _fase = Fase.Cacando;
                break;

            case Fase.Cacando:
                ProcessarCaca();
                break;
        }
    }

    private static void IniciarRodada()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null || gd.AllPlayers.Count == 0) return;

            var vivos = new List<PlayerControl>();
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var p = gd.AllPlayers[i]?.Object;
                if (p != null && !p.Data.IsDead && !p.Data.Disconnected) vivos.Add(p);
            }
            if (vivos.Count < 2) return;

            var rei = vivos[UnityEngine.Random.Range(0, vivos.Count)];

            _infectados.Clear();
            _pertoDesde.Clear();
            _infectados.Add(rei.PlayerId);

            _horaAcordar = Time.time + SegundosParaAcordar;
            _horaFim = _horaAcordar + SegundosDeCaca;
            _fase = Fase.Dormindo;

            Plugin.Logger.LogInfo("Modo Alienígena: rodada iniciada. Rei = " + rei.Data.PlayerName);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Modo Alienígena (iniciar): " + e.Message);
        }
    }

    private static void ProcessarCaca()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return;

            // Junta quem está vivo e quem está infectado / não infectado.
            var vivos = new List<PlayerControl>();
            int totalVivos = 0;
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var p = gd.AllPlayers[i]?.Object;
                if (p == null || p.Data.IsDead || p.Data.Disconnected) continue;
                totalVivos++;
                vivos.Add(p);
            }

            // Checa infecção por proximidade: qualquer infectado perto de qualquer um que não é.
            foreach (var cacador in vivos)
            {
                if (!_infectados.Contains(cacador.PlayerId)) continue;

                foreach (var alvo in vivos)
                {
                    if (_infectados.Contains(alvo.PlayerId)) continue;

                    float dist = Vector2.Distance(cacador.GetTruePosition(), alvo.GetTruePosition());
                    if (dist <= DistanciaParaInfectar)
                    {
                        float desde = _pertoDesde.TryGetValue(alvo.PlayerId, out var h) ? h : Time.time;
                        if (!_pertoDesde.ContainsKey(alvo.PlayerId)) _pertoDesde[alvo.PlayerId] = Time.time;

                        if (Time.time - desde >= SegundosGrudadoParaInfectar)
                        {
                            Infectar(alvo);
                        }
                    }
                    else if (_pertoDesde.ContainsKey(alvo.PlayerId))
                    {
                        _pertoDesde.Remove(alvo.PlayerId);
                    }
                }
            }

            // Condição de vitória dos aliens: todo mundo vivo está infectado.
            if (_infectados.Count >= totalVivos)
            {
                TerminarRodada(aliensGanharam: true);
                return;
            }

            // Condição de vitória dos tripulantes: tempo acabou e sobrou alguém não infectado.
            if (Time.time >= _horaFim)
            {
                TerminarRodada(aliensGanharam: false);
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Modo Alienígena (caça): " + e.Message);
        }
    }

    private static void Infectar(PlayerControl alvo)
    {
        _infectados.Add(alvo.PlayerId);
        _pertoDesde.Remove(alvo.PlayerId);
        try
        {
            alvo.RpcSetColor((byte)Nearest(CorAlien));
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Modo Alienígena (trocar cor): " + e.Message);
        }
        try { PlayerControl.LocalPlayer.RpcSendChat(alvo.Data.PlayerName + " foi infectado!"); }
        catch { }
    }

    /// <summary>Acha a cor do jogo mais parecida com a cor desejada (o jogo só aceita índices fixos de cor).</summary>
    private static int Nearest(Color alvo)
    {
        int melhor = 0;
        float melhorDist = float.MaxValue;
        for (int i = 0; i < Palette.PlayerColors.Length; i++)
        {
            var c = Palette.PlayerColors[i];
            float dr = c.r - alvo.r, dg = c.g - alvo.g, db = c.b - alvo.b;
            float d = dr * dr + dg * dg + db * db;
            if (d < melhorDist) { melhorDist = d; melhor = i; }
        }
        return melhor;
    }

    private static void TerminarRodada(bool aliensGanharam)
    {
        _fase = Fase.Terminado;
        string msg = aliensGanharam
            ? "Todos foram infectados! Os aliens venceram."
            : "O tempo acabou! Pelo menos um tripulante sobreviveu e a tripulação venceu.";
        try { PlayerControl.LocalPlayer.RpcSendChat(msg); } catch { }
        Plugin.Logger.LogInfo("Modo Alienígena: " + msg);

        // Tenta encerrar a partida chamando a função normal de fim de jogo do Among Us.
        try
        {
            var gm = GameManager.Instance;
            if (gm != null)
            {
                var metodo = gm.GetType().GetMethod("RpcEndGame");
                if (metodo != null)
                {
                    // GameOverReason.ImpostorsByKill = 0, CrewmatesByTask = 1 (valores do próprio jogo).
                    object motivo = Enum.ToObject(metodo.GetParameters()[0].ParameterType, aliensGanharam ? 0 : 1);
                    metodo.Invoke(gm, new object[] { motivo, false });
                }
                else
                {
                    Plugin.Logger.LogWarning("Modo Alienígena: não achei como encerrar a partida sozinho; termine manualmente.");
                }
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Modo Alienígena (encerrar partida): " + e.Message);
        }
    }
}
