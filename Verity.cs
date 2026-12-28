using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>Card do menu para o Verity.</summary>
public class ModVerity : IMod
{
    public string Id => "verity";
    public string Nome => "Verity (BETA — pode apresentar erros)";
    public string Descricao => "Só o ícone/voz são só seus: ele te segue, avisa sabotagem e tarefa, e QUALQUER jogador pode perguntar no chat com /verity.";
    public string Autor => "Ursinzz — ideia de Berry 💡";
    public string Icone => "verity";
    public bool Disponivel => true;

    public void Definir(bool ligado) => Verity.Ativo = ligado;
}

/// <summary>
/// Verity: um "assistente" que fala pelo chat (visível a todos, sempre avisando que é mensagem
/// automática do mod) e também te avisa com um ícone + uma caixinha na tela + voz, que só
/// existem no SEU computador — ninguém mais vê ou ouve isso.
///
/// Qualquer jogador pode perguntar digitando "/verity <pergunta>" no chat.
/// </summary>
internal static class Verity
{
    public static bool Ativo;
    private const string Prefixo = "/verity";

    private static float _proximaSabotagemEm;
    private static float _proximoLembreteDeTarefa;
    private static readonly List<(float hora, string pergunta, string quemPerguntou)> _filaDeRespostas = new();
    private static string _ultimaFalaLocal = "";

    // ---------- "questionar": o Verity vai ficando irritado e, se insistirem, tem um surto ----------
    private static int _vezesQuestionado;
    private static bool _emSurto;
    private static readonly List<(float hora, byte playerId, string nome)> _filaDeExpulsao = new();
    private static bool _mapaEstavaCarregadoVerity;

    // ---------- caixinha local (só o host vê) ----------
    private static string _caixaTexto = "";
    private static float _caixaAte;

    public static void AplicarPatches(Harmony harmony)
    {
        try
        {
            var atualizarSistema = AccessTools.Method(typeof(ShipStatus), "UpdateSystem", new[] { typeof(SystemTypes), typeof(PlayerControl), typeof(byte) });
            if (atualizarSistema != null)
                harmony.Patch(atualizarSistema, postfix: new HarmonyMethod(typeof(Verity), nameof(PosfixoSabotagem)));
            else
                Plugin.Logger.LogWarning("Verity: não achei UpdateSystem; sem narração de sabotagem.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (patch sabotagem): " + e.Message); }

        try
        {
            var enviarChat = AccessTools.Method(typeof(PlayerControl), "RpcSendChat", new[] { typeof(string) });
            if (enviarChat != null)
                harmony.Patch(enviarChat, postfix: new HarmonyMethod(typeof(Verity), nameof(PosfixoChat)));
            else
                Plugin.Logger.LogWarning("Verity: não achei RpcSendChat; sem resposta a comandos.");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (patch chat): " + e.Message); }
    }

    /// <summary>Chamado uma vez por frame pelo menu (roda só no host).</summary>
    public static void Processar()
    {
        if (!Ativo) return;

        for (int i = _filaDeRespostas.Count - 1; i >= 0; i--)
        {
            if (Time.time < _filaDeRespostas[i].hora) continue;
            var (_, pergunta, quem) = _filaDeRespostas[i];
            _filaDeRespostas.RemoveAt(i);
            Responder(pergunta, quem);
        }

        try { LembrarTarefaSeNecessario(); }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (lembrete de tarefa): " + e.Message); }

        bool mapaCarregado = ShipStatus.Instance != null;
        if (mapaCarregado && !_mapaEstavaCarregadoVerity) { _vezesQuestionado = 0; _emSurto = false; _filaDeExpulsao.Clear(); }
        _mapaEstavaCarregadoVerity = mapaCarregado;

        try { ProcessarFilaDeExpulsao(); }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (expulsao): " + e.Message); }
    }

    private static void ProcessarFilaDeExpulsao()
    {
        if (_filaDeExpulsao.Count == 0) return;
        var cliente = AmongUsClient.Instance;
        if (cliente == null || !cliente.AmHost) return;

        for (int i = _filaDeExpulsao.Count - 1; i >= 0; i--)
        {
            var (hora, playerId, nome) = _filaDeExpulsao[i];
            if (Time.time < hora) continue;
            _filaDeExpulsao.RemoveAt(i);
            try
            {
                cliente.KickPlayer(playerId, false);
                string msg = "💀 " + nome + " foi expulso pelo Verity.";
                PlayerControl.LocalPlayer.RpcSendChat(msg);
                MostrarNaCaixa(msg);
            }
            catch (Exception e) { Plugin.Logger.LogWarning("Verity (expulsar " + nome + "): " + e.Message); }
        }
    }

    /// <summary>Desenha o ícone do Verity seguindo o host, e a caixinha de avisos. Só na SUA tela.</summary>
    public static void Desenhar(float larguraTela, float alturaTela)
    {
        if (!Ativo) return;
        try { DesenharIcone(); } catch { }
        try { DesenharCaixa(larguraTela, alturaTela); } catch { }
    }

    private static void DesenharIcone()
    {
        var eu = PlayerControl.LocalPlayer;
        var cam = Camera.main;
        if (eu == null || cam == null) return;

        Vector3 posMundo = eu.GetTruePosition() + new Vector2(0f, 0.9f);
        Vector3 tela = cam.WorldToScreenPoint(posMundo);
        if (tela.z <= 0f) return;

        float s = Mathf.Max(0.75f, Screen.height / 1080f);
        float x = tela.x / s - 14f;
        float y = (Screen.height - tela.y) / s - 14f;

        var tex = MenuMods.Ui.Imagens.IconeVerity;
        if (tex != null)
        {
            GUI.DrawTexture(new Rect(x, y, 32f, 32f), tex, ScaleMode.ScaleToFit, true);
        }
        else
        {
            var antes = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.1f, 0.95f);
            GUI.DrawTexture(new Rect(x, y, 28f, 28f), Texture2D.whiteTexture);
            GUI.color = new Color(0.15f, 0.1f, 0f, 1f);
            GUI.Label(new Rect(x, y - 2f, 28f, 20f), "V");
            GUI.color = antes;
        }
    }

    private static void DesenharCaixa(float larguraTela, float alturaTela)
    {
        if (Time.time >= _caixaAte || string.IsNullOrEmpty(_caixaTexto)) return;

        float largura = 420f;
        float altura = 70f;
        var r = new Rect((larguraTela - largura) / 2f, alturaTela - altura - 90f, largura, altura);

        var antes = GUI.color;
        GUI.color = new Color(0.07f, 0.08f, 0.13f, 0.92f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.85f, 0.1f, 1f);
        GUI.DrawTexture(new Rect(r.x, r.y, 6f, r.height), Texture2D.whiteTexture);   // tarja amarela na lateral
        GUI.color = Color.white;
        GUI.Label(new Rect(r.x + 18f, r.y + 8f, r.width - 30f, r.height - 16f), _caixaTexto);
        GUI.color = antes;
    }

    private static void MostrarNaCaixa(string texto)
    {
        _caixaTexto = "🟡 Verity: " + texto;
        _caixaAte = Time.time + 7f;
    }

    // ---------- sabotagem (experimental) ----------

    private static void PosfixoSabotagem(SystemTypes systemType, PlayerControl player)
    {
        try
        {
            if (!Ativo) return;
            var cliente = AmongUsClient.Instance;
            if (cliente == null || !cliente.AmHost) return;
            if (Time.time < _proximaSabotagemEm) return;

            string msg = systemType switch
            {
                SystemTypes.Electrical => "a luz foi sabotada!",
                SystemTypes.LifeSupp => "o oxigênio foi sabotado! Corram para resolver!",
                SystemTypes.Reactor => "o reator foi sabotado!",
                SystemTypes.HeliSabotage => "sabotagem ativada!",
                SystemTypes.Comms => "as comunicações foram sabotadas!",
                _ => null
            };
            if (msg == null) return;

            _proximaSabotagemEm = Time.time + 3f;
            PlayerControl.LocalPlayer.RpcSendChat("👽 Verity: " + msg + " (mensagem automática do mod, não é o host falando)");
            MostrarNaCaixa(msg);
            Falar("Verity: " + msg);
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (sabotagem): " + e.Message); }
    }

    /// <summary>A cada ~45s, lembra o HOST (só para ele, não vai no chat) de quantas tarefas faltam.</summary>
    private static void LembrarTarefaSeNecessario()
    {
        if (Time.time < _proximoLembreteDeTarefa) return;
        _proximoLembreteDeTarefa = Time.time + 45f;

        var eu = PlayerControl.LocalPlayer;
        if (eu == null || eu.myTasks == null) return;

        int faltam = 0;
        foreach (var t in eu.myTasks) if (t != null && !t.IsComplete) faltam++;
        if (faltam <= 0) return;

        string txt = "você ainda tem " + faltam + (faltam == 1 ? " tarefa pendente." : " tarefas pendentes.");
        MostrarNaCaixa(txt);
        Falar("Verity: " + txt);
    }

    // ---------- comandos de chat (qualquer jogador pode perguntar) ----------

    private static void PosfixoChat(PlayerControl __instance, string chatText)
    {
        try
        {
            if (!Ativo || string.IsNullOrWhiteSpace(chatText)) return;
            var cliente = AmongUsClient.Instance;
            if (cliente == null || !cliente.AmHost) return;   // só o host processa a resposta (ele é quem roda o mod)
            if (__instance == null) return;
            if (!chatText.TrimStart().StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase)) return;

            string pergunta = chatText.Trim().Substring(Prefixo.Length).Trim();
            string quem = __instance.Data != null ? __instance.Data.PlayerName : "Alguém";
            _filaDeRespostas.Add((Time.time + 1.2f, pergunta, quem));
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (comando): " + e.Message); }
    }

    private static void Responder(string pergunta, string quemPerguntou)
    {
        string p = (pergunta ?? "").ToLowerInvariant();
        string resposta;

        if (p.Length == 0 || p.Contains("ajuda") || p.Contains("comandos"))
            resposta = "comandos: 'dica impostor', 'sabotagem', 'tarefa', 'vivos', 'piada', 'oi' ou 'questionar' (cuidado...).";
        else if (p.Contains("question"))
        {
            Questionar(quemPerguntou);
            return;   // o próprio Questionar já manda a mensagem, no formato dele
        }
        else if (p.Contains("impostor") || p.Contains("dica"))
            resposta = GerarDicaDeImpostor();
        else if (p.Contains("sabot"))
            resposta = "fique de olho em luz, oxigênio e reator — eu aviso assim que alguém sabotar algo.";
        else if (p.Contains("tarefa") || p.Contains("task"))
            resposta = "eu só sei dizer QUANTAS tarefas faltam para o host, ainda não sei o nome de cada uma.";
        else if (p.Contains("vivos") || p.Contains("quantos"))
            resposta = ContarVivos();
        else if (p.Contains("piada") || p.Contains("engra"))
            resposta = PiadaAleatoria();
        else if (p.Contains("oi") || p.Contains("ola") || p.Contains("olá"))
            resposta = "oi! manda '/verity ajuda' para ver o que eu sei responder.";
        else
            resposta = "não entendi a pergunta. Manda '/verity ajuda' para ver as opções.";

        string msg = "🤖 " + quemPerguntou + " perguntou: \"" + pergunta + "\" | Verity responde: " + resposta +
                     " (mensagem automática do mod, não é o host falando)";
        if (msg.Length > 250) msg = msg.Substring(0, 247) + "...";

        try { PlayerControl.LocalPlayer.RpcSendChat(msg); } catch (Exception e) { Plugin.Logger.LogWarning("Verity (responder): " + e.Message); }
        MostrarNaCaixa(quemPerguntou + " perguntou \"" + pergunta + "\" — " + resposta);
        Falar(resposta);
    }

    private static void Questionar(string quem)
    {
        _vezesQuestionado++;

        if (_emSurto) return;   // já surtou nessa rodada, não precisa mais nada

        const int limiteParaSurtar = 3;

        if (_vezesQuestionado < limiteParaSurtar)
        {
            string[] respostasIrritadas =
            {
                "...por que você perguntou isso? Que pergunta estranha.",
                "hm. Isso foi bizarro de perguntar. Não pergunte de novo.",
                "VOCÊ JÁ PERGUNTOU ISSO. Pare. Pare agora.",
            };
            int indice = Mathf.Min(_vezesQuestionado - 1, respostasIrritadas.Length - 1);
            string msg = "👁️ " + quem + " perguntou algo muito estranho ao Verity... Verity responde: " + respostasIrritadas[indice] +
                         " (mensagem automática do mod, não é o host falando)";
            try { PlayerControl.LocalPlayer.RpcSendChat(msg); } catch { }
            MostrarNaCaixa(respostasIrritadas[indice]);
            Falar(respostasIrritadas[indice]);
            return;
        }

        // Chegou no limite: o Verity "surta".
        _emSurto = true;
        string aviso = "👁️👁️👁️ " + quem + " insistiu DEMAIS. O VERITY NÃO AGUENTOU MAIS. ELE VAI COMEÇAR A EXPULSAR TODO MUNDO...";
        try { PlayerControl.LocalPlayer.RpcSendChat(aviso); } catch { }
        MostrarNaCaixa("...eu avisei para não perguntar de novo.");
        Falar("Eu avisei para não perguntar de novo.");

        AgendarExpulsaoGeral();
    }

    /// <summary>Põe todo mundo (menos o host) numa fila de expulsão, um de cada vez, bem devagar.</summary>
    private static void AgendarExpulsaoGeral()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return;
            var eu = PlayerControl.LocalPlayer;

            float atraso = 4f;
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                if (info == null || info.Disconnected) continue;
                if (eu != null && info.PlayerId == eu.PlayerId) continue;   // o host nunca se expulsa
                _filaDeExpulsao.Add((Time.time + atraso, info.PlayerId, info.PlayerName));
                atraso += 4f;
            }
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (agendar expulsão): " + e.Message); }
    }

    private static string ContarVivos()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return "não consigo ver os jogadores agora.";
            int vivos = 0, total = 0;
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                if (info == null || info.Disconnected) continue;
                total++;
                if (!info.IsDead) vivos++;
            }
            return vivos + " de " + total + " jogadores ainda estão vivos.";
        }
        catch { return "não consegui contar agora."; }
    }

    private static string PiadaAleatoria()
    {
        string[] piadas =
        {
            "por que o tripulante não entra na internet? Porque tem medo de vírus!",
            "o que o impostor disse pro duto? Nos vemos por aí!",
            "eu ia contar uma piada sobre sabotagem, mas desliguei as luzes antes do final.",
        };
        return piadas[UnityEngine.Random.Range(0, piadas.Length)];
    }

    /// <summary>
    /// O alvo escolhido é sempre um impostor de verdade (o host enxerga esse dado por trás das
    /// câmeras). Mas a dica NUNCA fala o nome — só características, para não entregar fácil.
    /// </summary>
    private static string GerarDicaDeImpostor()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return "não consigo ver os papéis agora.";

            var impostoresVivos = new List<NetworkedPlayerInfo>();
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                if (info == null || info.IsDead || info.Disconnected) continue;
                if (info.Role != null && info.Role.IsImpostor) impostoresVivos.Add(info);
            }
            if (impostoresVivos.Count == 0) return "não encontrei nenhum impostor vivo.";

            var alvo = impostoresVivos[UnityEngine.Random.Range(0, impostoresVivos.Count)];
            string cor = "desconhecida";
            try { cor = Palette.GetColorName(alvo.DefaultOutfit.ColorId); }
            catch { }

            string[] frases =
            {
                "um dos impostores usa a cor " + cor + ". Fiquem de olho em quem anda sozinho.",
                "alguém da cor " + cor + " evitou ficar perto de câmeras a partida toda.",
                "o jogador de cor " + cor + " pode não ser tão inocente quanto parece.",
                "preste atenção em quem anda perto de dutos — talvez alguém de cor " + cor + "...",
            };
            return frases[UnityEngine.Random.Range(0, frases.Length)];
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Verity (dica): " + e.Message);
            return "deu um erro aqui, tenta de novo.";
        }
    }

    // ---------- voz (TTS), só no seu computador, só no Windows ----------

    private static void Falar(string texto)
    {
        if (texto == _ultimaFalaLocal) return;
        _ultimaFalaLocal = texto;
        try { VerityVoz.Falar(texto); }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (voz): " + e.Message); }
    }
}
