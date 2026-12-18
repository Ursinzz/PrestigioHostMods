using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace MenuMods.Core;

/// <summary>Opção simples de liga/desliga (não mexe em DLL de ninguém).</summary>
public class OpcaoSimples : IMod
{
    public string Id { get; }
    public string Nome { get; }
    public string Descricao { get; }
    public string Autor { get; }
    public bool Disponivel => true;

    public OpcaoSimples(string id, string nome, string descricao, string autor)
    {
        Id = id; Nome = nome; Descricao = descricao; Autor = autor;
    }

    public void Definir(bool ligado) => AcaoExpulsar.Ativa = ligado;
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
