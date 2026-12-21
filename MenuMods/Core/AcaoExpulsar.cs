using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>
/// Mod único: o primeiro a votar é avisado no chat, morre (se o jogo deixar) e é expulso da sala.
/// Usa o "motor" do Chavinho (detecta o primeiro voto) e liga/desliga tudo junto.
/// </summary>
public class ModPrimeiroAVotar : IMod
{
    private readonly ReflectionToggleMod _motor = new ReflectionToggleMod(
        id: "motor-chavinho", nome: "motor", descricao: "", autor: "Chavinho",
        assembly: "PrimeiroAVotarMorre", tipo: "PrimeiroAVotarMorre.Plugin", membro: "Ativado");

    public string Id => "primeiro-a-votar";
    public string Nome => "Primeiro a Votar Morre";
    public string Descricao => "O primeiro a votar na reunião é avisado no chat, morre e é expulso da sala depois de 2 segundos.";
    public string Autor => "Ursinzz (base do Chavinho)";
    public string Icone => "doe";
    public bool Disponivel => _motor.Disponivel;

    public void Definir(bool ligado)
    {
        _motor.Definir(ligado);
        AcaoExpulsar.Ativa = ligado;
    }
}

internal static class AcaoExpulsar
{
    public static bool Ativa;

    private class Item { public PlayerControl Alvo; public float Hora; }
    private static readonly List<Item> _fila = new();

    /// <summary>Troca o "matar" do mod do Chavinho por: avisar no chat, tentar matar e expulsar.</summary>
    public static void Aplicar(Harmony harmony)
    {
        var tipo = AccessTools.TypeByName("PrimeiroAVotarMorre.FirstVote");
        var metodo = tipo == null ? null : AccessTools.Method(tipo, "Matar");
        if (metodo == null)
        {
            Plugin.Logger.LogWarning("Mod do Chavinho não encontrado; opção de expulsar desativada.");
            return;
        }
        harmony.Patch(metodo, prefix: new HarmonyMethod(typeof(AcaoExpulsar), nameof(Prefixo)));
        Plugin.Logger.LogInfo("Opção de expulsar conectada ao mod do Chavinho.");
    }

    // Retorna false = pula o "matar" original.
    public static bool Prefixo(PlayerControl __0)
    {
        if (!Ativa) return true;
        try
        {
            var cliente = AmongUsClient.Instance;
            if (cliente == null || !cliente.AmHost || __0 == null) return true;
            if (__0 == PlayerControl.LocalPlayer) return true;   // host não se expulsa

            string nome = __0.Data != null ? __0.Data.PlayerName : "Alguém";

            try { PlayerControl.LocalPlayer.RpcSendChat(nome + " votou primeiro e vai ser expulso!"); }
            catch (Exception e) { Plugin.Logger.LogWarning("Chat: " + e.Message); }

            TentarMatar(__0);

            _fila.Add(new Item { Alvo = __0, Hora = Time.time + 2f });
            return false;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Erro na ação de expulsar: " + e.Message);
            return true;
        }
    }

    private static void TentarMatar(PlayerControl alvo)
    {
        try
        {
            var metodo = typeof(PlayerControl).GetMethod("RpcMurderPlayer");
            if (metodo == null) return;
            var ps = metodo.GetParameters();
            object[] args = ps.Length >= 2 ? new object[] { alvo, true } : new object[] { alvo };
            metodo.Invoke(PlayerControl.LocalPlayer, args);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning("Matar: " + e.Message);
        }
    }

    /// <summary>Chamado todo frame: expulsa quem já passou do tempo.</summary>
    public static void Processar()
    {
        if (_fila.Count == 0) return;
        for (int i = _fila.Count - 1; i >= 0; i--)
        {
            var item = _fila[i];
            if (Time.time < item.Hora) continue;
            _fila.RemoveAt(i);
            try
            {
                var cliente = AmongUsClient.Instance;
                if (cliente != null && cliente.AmHost && item.Alvo != null)
                    cliente.KickPlayer(item.Alvo.OwnerId, false);   // troque false por true para BANIR
            }
            catch (Exception e)
            {
                Plugin.Logger.LogError("Erro ao expulsar: " + e.Message);
            }
        }
    }
}
