using System;
using HarmonyLib;

namespace MenuMods.Core;

/// <summary>
/// Deixa só o "Tudo Meta" ativo na DLL do Chavinho: desliga, sem mexer no arquivo dele, os comandos
/// extras /setrole (que também liga o Metavíbora), /limitarfuncao e /liberarfuncao.
/// </summary>
internal static class LimparTudoMeta
{
    private const string Aviso = "Comando desativado: neste pacote só o Tudo Meta está disponível.";

    public static void Aplicar(Harmony harmony)
    {
        Bloquear(harmony, "MetaVibora.SetRole", "Command");
        Bloquear(harmony, "MetaVibora.TudoMeta", "Limit");
    }

    private static void Bloquear(Harmony harmony, string nomeDoTipo, string nomeDoMetodo)
    {
        var tipo = AccessTools.TypeByName(nomeDoTipo);
        var metodo = tipo == null ? null : AccessTools.Method(tipo, nomeDoMetodo);
        if (metodo == null)
        {
            Plugin.Logger.LogInfo("TudoMeta: " + nomeDoTipo + "." + nomeDoMetodo + " não encontrado (nada a desativar).");
            return;
        }
        harmony.Patch(metodo, prefix: new HarmonyMethod(typeof(LimparTudoMeta), nameof(Prefixo)));
        Plugin.Logger.LogInfo("TudoMeta: comando extra desativado (" + nomeDoTipo + "." + nomeDoMetodo + ").");
    }

    // Retorna false = não executa o comando original e devolve o aviso no lugar.
    public static bool Prefixo(ref string __result)
    {
        __result = Aviso;
        return false;
    }
}
