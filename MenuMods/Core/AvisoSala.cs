using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>
/// Avisa no chat do lobby que a sala é modificada. Só o HOST envia.
/// Manda uma mensagem a cada alguns segundos e também logo depois que alguém entra.
/// </summary>
internal static class AvisoSala
{
    private static ConfigEntry<bool> _ativo;
    private static ConfigEntry<bool> _avisarEntrada;
    private static ConfigEntry<int> _intervalo;
    private static ConfigEntry<string> _texto;
    private static ConfigEntry<bool> _mostrarMods;
    private static ConfigEntry<bool> _soComModLigado;

    private static float _proximo;
    private static int _jogadoresAntes;
    private static float _avisoEntrada = -1f;
    private static bool _erroChatLogado;

    public static void Iniciar(ConfigFile c)
    {
        const string sec = "AvisoSala";
        _ativo = c.Bind(sec, "Ativo", true, "Liga/desliga o aviso automático de sala modificada");
        _avisarEntrada = c.Bind(sec, "AvisarQuandoAlguemEntrar", true, "Manda o aviso assim que um jogador novo entra na sala");
        _intervalo = c.Bind(sec, "IntervaloSegundos", 15, new ConfigDescription(
            "De quantos em quantos segundos repete o aviso", new AcceptableValueList<int>(10, 15, 20)));
        _texto = c.Bind(sec, "Texto", "Esta sala está modificada com Prestigio Host Mods", "Texto do aviso");
        _mostrarMods = c.Bind(sec, "MostrarModsAtivos", true, "Acrescenta os nomes dos mods que estão ligados");
        _soComModLigado = c.Bind(sec, "SoQuandoHaModLigado", true, "Só avisa se pelo menos um mod estiver ligado no menu");
    }

    // ---------- usados pelo painel de Configurações ----------
    public static bool Ativo { get => _ativo.Value; set => _ativo.Value = value; }
    public static bool AvisarNaEntrada { get => _avisarEntrada.Value; set => _avisarEntrada.Value = value; }
    public static int IntervaloSegundos { get => _intervalo.Value; set => _intervalo.Value = value; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ContarJogadores()
    {
        var gd = GameData.Instance;
        return (gd != null && gd.AllPlayers != null) ? gd.AllPlayers.Count : 0;
    }

    /// <summary>Chamado todo frame pelo menu.</summary>
    public static void Processar(bool noLobby, bool souHost)
    {
        if (_ativo == null || !_ativo.Value) return;

        if (!noLobby || !souHost)
        {
            _jogadoresAntes = 0;
            _avisoEntrada = -1f;
            return;
        }

        float agora = Time.time;
        int n = ContarJogadores();

        // Alguém novo entrou: avisa logo em seguida (se essa sub-opção estiver ligada)
        if (_avisarEntrada.Value && _jogadoresAntes > 0 && n > _jogadoresAntes) _avisoEntrada = agora + 1.5f;
        _jogadoresAntes = n;

        if (n <= 1) return;   // sala só com o host: não precisa avisar ninguém

        if (_avisoEntrada >= 0f && agora >= _avisoEntrada)
        {
            _avisoEntrada = -1f;
            Enviar();
            return;
        }

        if (agora >= _proximo) Enviar();
    }

    private static void Enviar()
    {
        _proximo = Time.time + _intervalo.Value;

        var ligados = new List<string>();
        foreach (var m in GerenciadorPrestigio.Mods)
        {
            if (GerenciadorPrestigio.EstaLigado(m)) ligados.Add(m.Nome);
        }
        if (_soComModLigado.Value && ligados.Count == 0) return;

        string msg = _texto.Value;
        if (_mostrarMods.Value && ligados.Count > 0) msg += " (ativos: " + string.Join(", ", ligados) + ")";
        if (msg.Length > 100) msg = msg.Substring(0, 97) + "...";   // o chat do jogo aceita no máximo 100 letras

        var eu = PlayerControl.LocalPlayer;
        if (eu == null) return;

        bool ok = eu.RpcSendChat(msg);
        if (!ok && !_erroChatLogado)
        {
            _erroChatLogado = true;
            Plugin.Logger.LogWarning("O jogo recusou a mensagem de aviso (chat desativado ou em chat rápido na sua conta?).");
        }
    }
}
