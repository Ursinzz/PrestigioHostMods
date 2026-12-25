using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>Card do menu para o Modo Alienígena. A lógica de verdade fica em AlienInfeccao.</summary>
public class ModoAlienigena : IMod
{
    public string Id => "modo-alienigena";
    public string Nome => "Modo Alienígena: Infecção";
    public string Descricao => "Você (host) vira o Alien Rei secreto. Depois de 15s, tem 2 minutos para infectar todos chegando perto. Sem impostores, sem denúncia de corpo.";
    public string Autor => "Ursinzz";
    public string Icone => "alienigena";
    public bool Disponivel => true;

    public void Definir(bool ligado) => AlienInfeccao.Ativo = ligado;
}

/// <summary>
/// Lógica do modo (só roda no host).
///
/// IMPORTANTE: como os mods só existem no computador do host, não tem como avisar em segredo
/// um jogador qualquer que ele foi sorteado — ele não tem o mod para receber esse aviso, e
/// avisar pelo chat contaria para todo mundo. Por isso o Alien Rei é sempre o HOST: o aviso
/// de "você é o Rei" aparece só na tela dele (desenhado pelo próprio menu), e para todo mundo
/// mais continua sendo surpresa quem está infectando.
///
/// Ninguém morre de verdade: "infectar" troca o NOME do jogador (prefixo 👽), porque o jogo
/// pode silenciosamente recusar/trocar uma cor repetida sem avisar, e nome não tem esse problema.
/// </summary>
internal static class AlienInfeccao
{
    public static bool Ativo;
    internal static bool BloquearDenunciaSeNecessario;

    /// <summary>Liga o patch que bloqueia a denúncia de corpo (chamado uma vez, no Plugin.cs).</summary>
    public static void AplicarBloqueioDeDenuncia(Harmony harmony)
    {
        try
        {
            var metodo = AccessTools.Method(typeof(PlayerControl), "ReportDeadBody");
            if (metodo == null) { Plugin.Logger.LogWarning("Modo Alienígena: não achei ReportDeadBody; a denúncia não será bloqueada."); return; }
            harmony.Patch(metodo, prefix: new HarmonyMethod(typeof(AlienInfeccao), nameof(PrefixoBloquearDenuncia)));
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (patch denúncia): " + e.Message); }
    }

    private static bool PrefixoBloquearDenuncia()
    {
        if (!Ativo || !BloquearDenunciaSeNecessario) return true;
        return false;   // cancela a denúncia enquanto o Modo Alienígena estiver rodando
    }

    private const float SegundosParaAcordar = 15f;
    private const float SegundosDeCaca = 120f;
    private const float DistanciaParaInfectar = 1.4f;
    private const float SegundosGrudadoParaInfectar = 1.0f;
    private const string PrefixoInfectado = "👽";

    internal enum Fase { Esperando, Dormindo, Cacando, Terminado }
    internal static Fase FaseAtual { get; private set; } = Fase.Esperando;
    internal static float HoraAcordar { get; private set; }
    internal static float HoraFim { get; private set; }

    private static readonly HashSet<byte> _infectados = new();
    private static readonly Dictionary<byte, float> _pertoDesde = new();
    private static readonly Dictionary<byte, string> _nomesOriginais = new();
    private static bool _mapaEstavaCarregado;
    private static bool _forceiSemImpostorEstaRodada;

    /// <summary>
    /// Chamado uma vez por frame pelo menu. "noLobby" vem do próprio menu (só serve para saber
    /// se ainda estamos na sala de espera). O "sou host" é checado aqui direto, porque esse modo
    /// também precisa rodar DURANTE a partida, não só no lobby.
    /// </summary>
    public static void Processar(bool noLobby)
    {
        if (!Ativo) { FaseAtual = Fase.Esperando; return; }

        var cliente = AmongUsClient.Instance;
        if (cliente == null || !cliente.AmHost) return;

        // Enquanto está no lobby, força 0 impostores nas opções da sala (sem isso, o jogo sorteia
        // impostores normalmente antes mesmo de começarmos a controlar o modo).
        if (noLobby)
        {
            try { ForcarZeroImpostoresNoLobby(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (opções): " + e.Message); }
        }

        BloquearDenunciaSeNecessario = FaseAtual == Fase.Dormindo || FaseAtual == Fase.Cacando;

        bool mapaCarregado = ShipStatus.Instance != null;

        if (mapaCarregado && !_mapaEstavaCarregado) IniciarRodada();
        _mapaEstavaCarregado = mapaCarregado;

        if (!mapaCarregado) { FaseAtual = Fase.Esperando; return; }

        switch (FaseAtual)
        {
            case Fase.Dormindo:
                if (Time.time >= HoraAcordar)
                {
                    FaseAtual = Fase.Cacando;
                    try { PlayerControl.LocalPlayer.RpcSendChat("👽 O Alien Rei acordou! A caçada começou."); }
                    catch { }
                }
                break;

            case Fase.Cacando:
                ProcessarCaca();
                break;
        }
    }

    /// <summary>Tenta deixar a sala com 0 impostores enquanto o modo estiver ligado (precisa estar no lobby).</summary>
    private static void ForcarZeroImpostoresNoLobby()
    {
        var cliente = AmongUsClient.Instance;
        if (cliente == null || !cliente.AmHost) return;
        var gom = GameOptionsManager.Instance;
        if (gom == null) return;

        var opcoes = gom.CurrentGameOptions;
        if (opcoes == null) return;

        var campo = opcoes.GetType().GetProperty("NumImpostors") as MemberInfo
                    ?? opcoes.GetType().GetField("NumImpostors");
        int atual = -1;
        if (campo is PropertyInfo pi) atual = (int)pi.GetValue(opcoes);
        else if (campo is FieldInfo fi) atual = (int)fi.GetValue(opcoes);
        if (atual == 0) return;

        if (campo is PropertyInfo pi2) pi2.SetValue(opcoes, 0);
        else if (campo is FieldInfo fi2) fi2.SetValue(opcoes, 0);

        var metodoAplicar = gom.GetType().GetMethod("RpcSyncOptions") ?? gom.GetType().GetMethod("SyncOptions");
        metodoAplicar?.Invoke(gom, metodoAplicar.GetParameters().Length == 0 ? Array.Empty<object>() : new object[] { opcoes });
    }

    private static void IniciarRodada()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null || gd.AllPlayers.Count == 0) return;
            var rei = PlayerControl.LocalPlayer;   // o Alien Rei é sempre o host (veja o comentário no topo do arquivo)
            if (rei == null) return;

            int vivos = 0;
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var p = gd.AllPlayers[i];
                if (p != null && !p.IsDead && !p.Disconnected) vivos++;
            }
            if (vivos < 2) return;

            _infectados.Clear();
            _pertoDesde.Clear();
            _nomesOriginais.Clear();
            _infectados.Add(rei.PlayerId);

            HoraAcordar = Time.time + SegundosParaAcordar;
            HoraFim = HoraAcordar + SegundosDeCaca;
            FaseAtual = Fase.Dormindo;

            try
            {
                PlayerControl.LocalPlayer.RpcSendChat(
                    "👽 MODO ALIENÍGENA: INFECÇÃO! Um jogador é o Alien Rei secreto. " +
                    "Em " + (int)SegundosParaAcordar + "s ele acorda e tem " + (int)(SegundosDeCaca / 60) +
                    " minutos para infectar todo mundo chegando perto. Sobreviva sem ser tocado até o fim para vencer!");
            }
            catch { }

            Plugin.Logger.LogInfo("Modo Alienígena: rodada iniciada. O Rei é o host.");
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

            var vivos = new List<PlayerControl>();
            int totalVivos = 0;
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var p = gd.AllPlayers[i]?.Object;
                if (p == null || p.Data.IsDead || p.Data.Disconnected) continue;
                totalVivos++;
                vivos.Add(p);
            }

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
                        if (Time.time - desde >= SegundosGrudadoParaInfectar) Infectar(alvo);
                    }
                    else if (_pertoDesde.ContainsKey(alvo.PlayerId))
                    {
                        _pertoDesde.Remove(alvo.PlayerId);
                    }
                }
            }

            if (_infectados.Count >= totalVivos) { TerminarRodada(aliensGanharam: true); return; }
            if (Time.time >= HoraFim) TerminarRodada(aliensGanharam: false);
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
            string nomeAtual = alvo.Data.PlayerName;
            if (!_nomesOriginais.ContainsKey(alvo.PlayerId)) _nomesOriginais[alvo.PlayerId] = nomeAtual;
            if (!nomeAtual.StartsWith(PrefixoInfectado))
                alvo.RpcSetName(PrefixoInfectado + " " + nomeAtual);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Modo Alienígena (trocar nome): " + e.Message);
        }

        try { PlayerControl.LocalPlayer.RpcSendChat(alvo.Data.PlayerName + " foi infectado!"); }
        catch { }
    }

    private static void TerminarRodada(bool aliensGanharam)
    {
        FaseAtual = Fase.Terminado;
        string msg = aliensGanharam
            ? "👽 Todos foram infectados! Os aliens venceram."
            : "🧑‍🚀 O tempo acabou! Pelo menos um tripulante sobreviveu e a tripulação venceu.";
        try { PlayerControl.LocalPlayer.RpcSendChat(msg); } catch { }
        Plugin.Logger.LogInfo("Modo Alienígena: " + msg);

        RestaurarNomes();

        try
        {
            var gm = GameManager.Instance;
            if (gm != null)
            {
                var metodo = gm.GetType().GetMethod("RpcEndGame");
                if (metodo != null)
                {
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

    private static void RestaurarNomes()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return;
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                if (info == null || !_nomesOriginais.TryGetValue(info.PlayerId, out var nomeOriginal)) continue;
                var p = info.Object;
                if (p != null) p.RpcSetName(nomeOriginal);
            }
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Modo Alienígena (restaurar nomes): " + e.Message);
        }
        _nomesOriginais.Clear();
    }
}
