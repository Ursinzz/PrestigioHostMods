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
    public string Nome => "Modo Alienígena: Infecção (BETA — pode apresentar erros)";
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
/// avisar pelo chat contaria para todo mundo. Por isso o Alien Rei é sempre o HOST.
///
/// Ninguém morre de verdade: "infectar" muda o NOME do jogador para verde com um emoji de
/// alien na frente (usando as mesmas tags de cor que o próprio jogo já aceita no nome).
/// Também bloqueamos o kill normal de impostor (se existir algum) e a denúncia de corpo,
/// e mandamos avisos pelo chat em vários momentos para ninguém ficar perdido.
/// </summary>
internal static class AlienInfeccao
{
    public static bool Ativo;
    internal static bool BloquearDenunciaSeNecessario;

    private const float SegundosParaAcordar = 15f;
    private const float SegundosDeCaca = 120f;
    private const float DistanciaParaInfectar = 1.4f;
    private const float SegundosGrudadoParaInfectar = 1.0f;
    private const string CorInfectado = "#39C462";   // verde
    private const string PrefixoInfectado = "👽 ";

    internal enum Fase { Esperando, Dormindo, Cacando, Terminado }
    internal static Fase FaseAtual { get; private set; } = Fase.Esperando;
    internal static float HoraAcordar { get; private set; }
    internal static float HoraFim { get; private set; }

    private static readonly HashSet<byte> _infectados = new();
    private static readonly Dictionary<byte, float> _pertoDesde = new();
    private static readonly Dictionary<byte, string> _nomesOriginais = new();
    private static readonly HashSet<int> _avisosDeTempoEnviados = new();
    private static bool _avisoDeAcordarEnviado;

    // ---------- ligar os bloqueios (chamado uma vez, no Plugin.cs) ----------

    public static void AplicarBloqueios(Harmony harmony)
    {
        // O gatilho de verdade do início de uma partida (é o mesmo que mods como o EHR usam).
        // Antes disso, a detecção pelo "ShipStatus.Instance" não disparava de forma confiável,
        // e por isso o modo inteiro parecia não fazer nada.
        try
        {
            var iniciarPartida = AccessTools.Method(typeof(AmongUsClient), "CoStartGame");
            if (iniciarPartida != null)
                harmony.Patch(iniciarPartida, postfix: new HarmonyMethod(typeof(AlienInfeccao), nameof(PosfixoInicioDePartida)));
            else
                Plugin.Logger.LogWarning("Modo Alienígena: não achei CoStartGame; o modo não vai iniciar sozinho.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (patch início): " + e.Message); }

        try
        {
            var checarMorte = AccessTools.Method(typeof(PlayerControl), "CheckMurder");
            if (checarMorte != null)
                harmony.Patch(checarMorte, prefix: new HarmonyMethod(typeof(AlienInfeccao), nameof(PrefixoBloquearMorte)));
            else
                Plugin.Logger.LogWarning("Modo Alienígena: não achei CheckMurder; mortes normais não serão bloqueadas.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (patch morte): " + e.Message); }

        try
        {
            var denunciar = AccessTools.Method(typeof(PlayerControl), "ReportDeadBody");
            if (denunciar != null)
                harmony.Patch(denunciar, prefix: new HarmonyMethod(typeof(AlienInfeccao), nameof(PrefixoBloquearDenuncia)));
            else
                Plugin.Logger.LogWarning("Modo Alienígena: não achei ReportDeadBody; a denúncia não será bloqueada.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (patch denúncia): " + e.Message); }

        try
        {
            var sabotagemLigada = AccessTools.Method(typeof(GameManager), "SabotagesEnabled");
            if (sabotagemLigada != null)
                harmony.Patch(sabotagemLigada, postfix: new HarmonyMethod(typeof(AlienInfeccao), nameof(PosfixoBloquearSabotagem)));
            else
                Plugin.Logger.LogWarning("Modo Alienígena: não achei SabotagesEnabled; a sabotagem não será bloqueada.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (patch sabotagem): " + e.Message); }
    }

    // Marcado quando uma partida nova começa a carregar. A rodada só é realmente
    // iniciada quando o mapa (ShipStatus) estiver pronto de verdade (ver Processar).
    private static bool _aguardandoMapa;

    private static void PosfixoInicioDePartida()
    {
        try
        {
            if (!Ativo) return;
            var cliente = AmongUsClient.Instance;
            if (cliente == null || !cliente.AmHost) return;
            _aguardandoMapa = true;
        }
        catch (Exception e) { Plugin.Logger.LogError("Modo Alienígena (posfixo início): " + e.Message); }
    }

    private static void PosfixoBloquearSabotagem(ref bool __result)
    {
        if (Ativo && (FaseAtual == Fase.Dormindo || FaseAtual == Fase.Cacando)) __result = false;
    }

    // Bloqueia QUALQUER morte normal (de impostor de verdade, se por algum motivo ainda existir
    // um) enquanto o Modo Alienígena estiver rodando. Ninguém deveria morrer de verdade nesse modo.
    private static bool PrefixoBloquearMorte()
    {
        if (!Ativo) return true;
        if (FaseAtual == Fase.Dormindo || FaseAtual == Fase.Cacando) return false;
        return true;
    }

    private static bool PrefixoBloquearDenuncia()
    {
        if (!Ativo || !BloquearDenunciaSeNecessario) return true;
        return false;
    }

    // ---------- laço principal ----------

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

        if (noLobby)
        {
            try { ForcarZeroImpostoresNoLobby(); }
            catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (opções): " + e.Message); }
        }

        BloquearDenunciaSeNecessario = FaseAtual == Fase.Dormindo || FaseAtual == Fase.Cacando;

        if (ShipStatus.Instance == null)
        {
            if (FaseAtual != Fase.Esperando) FaseAtual = Fase.Esperando;
            return;
        }

        if (_aguardandoMapa && FaseAtual == Fase.Esperando)
        {
            _aguardandoMapa = false;
            IniciarRodada();
        }

        switch (FaseAtual)
        {
            case Fase.Dormindo:
                ProcessarEspera();
                break;

            case Fase.Cacando:
                ProcessarCaca();
                break;
        }
    }

    /// <summary>Tenta deixar a sala com 0 impostores enquanto o modo estiver ligado (precisa estar no lobby).</summary>
    private static void ForcarZeroImpostoresNoLobby()
    {
        var gom = GameOptionsManager.Instance;
        var opcoes = gom?.CurrentGameOptions;
        if (opcoes == null) return;

        var tipo = opcoes.GetType();
        var prop = tipo.GetProperty("NumImpostors");
        var campo = (MemberInfo)prop ?? tipo.GetField("NumImpostors");
        if (campo == null) return;

        int atual = campo is PropertyInfo pi ? (int)pi.GetValue(opcoes) : (int)((FieldInfo)campo).GetValue(opcoes);
        if (atual == 0) return;

        if (campo is PropertyInfo pi2) pi2.SetValue(opcoes, 0);
        else ((FieldInfo)campo).SetValue(opcoes, 0);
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
            _avisosDeTempoEnviados.Clear();
            _infectados.Add(rei.PlayerId);
            _avisoDeAcordarEnviado = false;

            HoraAcordar = Time.time + SegundosParaAcordar;
            HoraFim = HoraAcordar + SegundosDeCaca;
            FaseAtual = Fase.Dormindo;

            Chat(
                "👽 === MODO ALIENÍGENA: INFECÇÃO === \n" +
                "Sem impostores e sem sabotagem neste modo — tarefas são só disfarce, o que importa é sobreviver. " +
                "Um jogador é o Alien Rei secreto (nem ele mesmo parece saber!). " +
                "Em " + (int)SegundosParaAcordar + "s ele acorda e começa a infectar. " +
                "Fique longe de nomes verdes 👽 — se um alien ficar perto de você por 1 segundo, você também vira alien! " +
                "Sobreviva sem ser infectado até o fim do tempo para a tripulação vencer.");

            Plugin.Logger.LogInfo("Modo Alienígena: rodada iniciada. O Rei é o host.");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Modo Alienígena (iniciar): " + e.Message);
        }
    }

    private static void ProcessarEspera()
    {
        float restante = HoraAcordar - Time.time;

        if (!_avisosDeTempoEnviados.Contains(-5) && restante <= 5f)
        {
            _avisosDeTempoEnviados.Add(-5);
            Chat("👽 Faltam 5 segundos para o Alien acordar... corram!");
        }

        if (restante <= 0f && !_avisoDeAcordarEnviado)
        {
            _avisoDeAcordarEnviado = true;
            FaseAtual = Fase.Cacando;
            Chat("👽👽👽 O ALIEN REI ACORDOU! A caçada começou — " + (int)(SegundosDeCaca / 60) + " minutos no relógio!");
        }
    }

    private static void ProcessarCaca()
    {
        try
        {
            AvisarTempoRestante();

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

    /// <summary>Avisa no chat em 90s, 60s, 30s e 10s restantes, para todo mundo sentir o tempo passando.</summary>
    private static void AvisarTempoRestante()
    {
        float restante = HoraFim - Time.time;
        foreach (int marco in new[] { 90, 60, 30, 10 })
        {
            if (restante <= marco && !_avisosDeTempoEnviados.Contains(marco))
            {
                _avisosDeTempoEnviados.Add(marco);
                Chat("⏱️ Faltam " + marco + " segundos para a tripulação vencer!");
            }
        }
    }

    private static void Infectar(PlayerControl alvo)
    {
        _infectados.Add(alvo.PlayerId);
        _pertoDesde.Remove(alvo.PlayerId);

        try
        {
            string nomeOriginal = _nomesOriginais.TryGetValue(alvo.PlayerId, out var guardado) ? guardado : alvo.Data.PlayerName;
            _nomesOriginais[alvo.PlayerId] = nomeOriginal;
            alvo.RpcSetName("<color=" + CorInfectado + ">" + PrefixoInfectado + nomeOriginal + "</color>");
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Modo Alienígena (trocar nome): " + e.Message);
        }

        string nome = alvo.Data?.PlayerName ?? "Alguém";
        Chat("👽 " + nome + " foi infectado e agora também é um Alien! Fique perto de alguém por 1 segundo para infectá-lo também.");
    }

    private static void TerminarRodada(bool aliensGanharam)
    {
        FaseAtual = Fase.Terminado;
        Chat(aliensGanharam
            ? "👽 Todos foram infectados! Os ALIENS venceram."
            : "🧑‍🚀 O tempo acabou! A TRIPULAÇÃO venceu — alguém resistiu até o fim.");
        Plugin.Logger.LogInfo("Modo Alienígena: fim de rodada. Aliens ganharam = " + aliensGanharam);

        RestaurarNomes();

        try
        {
            var gm = GameManager.Instance;
            var metodo = gm?.GetType().GetMethod("RpcEndGame");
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

    private static void Chat(string msg)
    {
        try { PlayerControl.LocalPlayer.RpcSendChat(msg); }
        catch (Exception e) { Plugin.Logger.LogWarning("Modo Alienígena (chat): " + e.Message); }
    }
}
