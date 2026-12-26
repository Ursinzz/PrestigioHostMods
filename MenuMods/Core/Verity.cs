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
    public string Descricao => "Narra sabotagens no chat e responde perguntas do host durante a votação. Digite no chat: /verity dica impostor | /verity sabotagem | /verity ajuda";
    public string Autor => "Ursinzz";
    public string Icone => null;
    public bool Disponivel => true;

    public void Definir(bool ligado) => Verity.Ativo = ligado;
}

/// <summary>
/// Verity: um "narrador" por chat, não um personagem visível no mapa (não dá para criar um
/// jogador extra visível a todos sem conectar um robô de verdade à partida — isso foge do que
/// um mod comum consegue fazer). O mais perto disso é equipar um PET amarelo nos cosméticos do
/// próprio jogo, que já é visível a todos e te segue.
///
/// O que o Verity faz de verdade:
///  - Avisa no chat quando uma sabotagem é ativada (experimental: pode dar falso positivo).
///  - Responde a comandos digitados pelo host no chat, por palavra-chave (não é uma IA de
///    verdade — é um sistema simples de perguntas e respostas combinadas).
/// </summary>
internal static class Verity
{
    public static bool Ativo;
    private const string Prefixo = "/verity";

    private static float _proximaSabotagemEm;   // evita avisar em rajada por causa do "amount"
    private static readonly List<(float hora, string pergunta)> _filaDeRespostas = new();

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

    /// <summary>Chamado uma vez por frame pelo menu, para despachar respostas com um pequeno atraso.</summary>
    public static void Processar()
    {
        if (_filaDeRespostas.Count == 0) return;
        for (int i = _filaDeRespostas.Count - 1; i >= 0; i--)
        {
            if (Time.time < _filaDeRespostas[i].hora) continue;
            var (_, pergunta) = _filaDeRespostas[i];
            _filaDeRespostas.RemoveAt(i);
            Responder(pergunta);
        }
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
                SystemTypes.Electrical => "💡 Verity: a luz foi sabotada!",
                SystemTypes.LifeSupp => "🫁 Verity: o oxigênio foi sabotado! Corram para resolver!",
                SystemTypes.Reactor => "☢️ Verity: o reator foi sabotado!",
                SystemTypes.HeliSabotage => "🚁 Verity: sabotagem ativada!",
                SystemTypes.Comms => "📡 Verity: as comunicações foram sabotadas!",
                _ => null
            };
            if (msg == null) return;

            _proximaSabotagemEm = Time.time + 3f;   // evita repetir várias vezes pelo mesmo evento
            PlayerControl.LocalPlayer.RpcSendChat(msg + " (mensagem automática do mod, não é o host falando)");
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (sabotagem): " + e.Message); }
    }

    // ---------- comandos de chat ----------

    private static void PosfixoChat(PlayerControl __instance, string chatText)
    {
        try
        {
            if (!Ativo || string.IsNullOrWhiteSpace(chatText)) return;
            var cliente = AmongUsClient.Instance;
            if (cliente == null || !cliente.AmHost) return;
            if (__instance == null || __instance != PlayerControl.LocalPlayer) return;   // só reage ao que O HOST digita
            if (!chatText.TrimStart().StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase)) return;

            string pergunta = chatText.Trim().Substring(Prefixo.Length).Trim();
            _filaDeRespostas.Add((Time.time + 1.2f, pergunta));   // pequeno atraso, pra parecer que "pensou"
        }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (comando): " + e.Message); }
    }

    private static void Responder(string pergunta)
    {
        string p = (pergunta ?? "").ToLowerInvariant();
        string resposta;

        if (p.Contains("ajuda") || p.Length == 0)
        {
            resposta = "comandos: 'dica impostor', 'sabotagem', 'tarefa' ou 'oi'.";
        }
        else if (p.Contains("impostor") || p.Contains("dica"))
        {
            resposta = GerarDicaDeImpostor();
        }
        else if (p.Contains("sabot"))
        {
            resposta = "fique de olho em luz, oxigênio e reator — eu aviso assim que alguém sabotar algo.";
        }
        else if (p.Contains("tarefa") || p.Contains("task"))
        {
            resposta = "eu não consigo ver as tarefas de todo mundo, só sei avisar sabotagens por enquanto.";
        }
        else if (p.Contains("oi") || p.Contains("ola") || p.Contains("olá"))
        {
            resposta = "oi! manda '/verity ajuda' para ver o que eu sei responder.";
        }
        else
        {
            resposta = "não entendi a pergunta. Manda '/verity ajuda' para ver as opções.";
        }

        string msg = "🤖 Pergunta do host: \"" + pergunta + "\" | Resposta do Verity: " + resposta +
                     " (mensagem automática do mod, não é o host falando)";
        if (msg.Length > 250) msg = msg.Substring(0, 247) + "...";

        try { PlayerControl.LocalPlayer.RpcSendChat(msg); }
        catch (Exception e) { Plugin.Logger.LogWarning("Verity (responder): " + e.Message); }
    }

    /// <summary>
    /// "Dica do impostor": usa os dados reais da partida que o host já enxerga por trás das
    /// câmeras (quem tem o papel de impostor), mas devolve uma frase vaga, pensada para soar
    /// como pista e não entregar o nome direto.
    /// </summary>
    private static string GerarDicaDeImpostor()
    {
        try
        {
            var gd = GameData.Instance;
            if (gd == null || gd.AllPlayers == null) return "não consigo ver os papéis agora.";

            var impostoresVivos = new List<string>();
            for (int i = 0; i < gd.AllPlayers.Count; i++)
            {
                var info = gd.AllPlayers[i];
                if (info == null || info.IsDead || info.Disconnected) continue;
                if (info.Role != null && info.Role.IsImpostor) impostoresVivos.Add(info.PlayerName);
            }
            if (impostoresVivos.Count == 0) return "não encontrei nenhum impostor vivo.";

            string alvo = impostoresVivos[UnityEngine.Random.Range(0, impostoresVivos.Count)];
            string[] frases =
            {
                alvo + " andou a partida toda perto de alguém, sem fazer nada suspeito... ou será que sim?",
                "fiquem de olho em " + alvo + " na próxima tarefa em grupo.",
                alvo + " evitou ficar sozinho em salas com câmera.",
                "alguém viu " + alvo + " saindo de um duto, ou foi impressão minha?",
            };
            return frases[UnityEngine.Random.Range(0, frases.Length)];
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Verity (dica): " + e.Message);
            return "deu um erro aqui, tenta de novo.";
        }
    }
}
