using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using MenuMods.Core;
using MenuMods.Ui;
using UnityEngine;

namespace MenuMods;

// SoftDependency = carrega DEPOIS do mod do amigo, para o menu achar a DLL dele.
[BepInPlugin(Id, "Prestigio Host Mods", Versao)]
[BepInDependency("chip.primeiroavotarmorre", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("meta.vibora", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Id = "prestigio.hostmod";
    public const string Versao = "3.4.0";

    internal static ManualLogSource Logger;
    internal static string Build = "?";
    internal static string AvisoCopias = "";

    public override void Load()
    {
        Logger = Log;

        try { Build = LerBuild(); AvisoCopias = ProcurarCopias(); }
        catch (Exception e) { Log.LogWarning("Carimbo/copias: " + e.Message); }

        // 1) Cria a interface PRIMEIRO: assim ela existe mesmo se outra parte falhar.
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<PrestigioMenuUI>();
            var go = new GameObject("PrestigioMenuUI");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<PrestigioMenuUI>();
            Log.LogInfo("Interface criada.");
        }
        catch (Exception e) { Log.LogError("FALHA ao criar a interface: " + e); }

        // 2) O resto, cada parte protegida separadamente
        try { Posicoes.Iniciar(Config); } catch (Exception e) { Log.LogError("FALHA nas posicoes: " + e); }
        try { AvisoSala.Iniciar(Config); } catch (Exception e) { Log.LogError("FALHA no aviso de sala: " + e); }
        try { GerenciadorPrestigio.Iniciar(Config); } catch (Exception e) { Log.LogError("FALHA na lista de mods: " + e); }
        try { AcaoExpulsar.Aplicar(new Harmony(Id)); } catch (Exception e) { Log.LogError("FALHA ao ligar a expulsao ao mod do Chavinho: " + e); }
        try { AlienInfeccao.AplicarBloqueios(new Harmony(Id + ".alien")); } catch (Exception e) { Log.LogError("FALHA ao bloquear mortes/denuncia do Modo Alienigena: " + e); }
        try { Verity.AplicarPatches(new Harmony(Id + ".verity")); } catch (Exception e) { Log.LogError("FALHA ao ligar o Verity: " + e); }
        try { LimparTudoMeta.Aplicar(new Harmony(Id + ".limpeza")); } catch (Exception e) { Log.LogError("FALHA ao desativar os comandos extras do TudoMeta: " + e); }

        Log.LogInfo("Prestigio Host Mods v" + Versao + " (build " + Build + ") carregado!");
        if (AvisoCopias.Length > 0) Log.LogWarning(AvisoCopias);
    }

    /// <summary>Lê o número do build e o commit que o GitHub gravou dentro da DLL.</summary>
    private static string LerBuild()
    {
        try
        {
            string run = "", commit = "";
            foreach (var o in typeof(Plugin).Assembly.GetCustomAttributes(typeof(AssemblyMetadataAttribute), false))
            {
                var a = (AssemblyMetadataAttribute)o;
                if (a.Key == "run") run = a.Value ?? "";
                else if (a.Key == "commit") commit = a.Value ?? "";
            }
            if (commit.Length > 7) commit = commit.Substring(0, 7);
            if (run.Length == 0) return "local";
            return "#" + run + " " + commit;
        }
        catch { return "?"; }
    }

    /// <summary>Procura cópias duplicadas do mod na pasta plugins (causa comum de "não atualizou").</summary>
    private static string ProcurarCopias()
    {
        try
        {
            var meus = new List<string>();
            var amigos = new List<string>();
            foreach (var arq in Directory.GetFiles(Paths.PluginPath, "*.dll", SearchOption.AllDirectories))
            {
                string nome = Path.GetFileName(arq);
                if (nome.StartsWith("PrestigioHostMod", StringComparison.OrdinalIgnoreCase) ||
                    nome.StartsWith("MenuMods", StringComparison.OrdinalIgnoreCase)) meus.Add(arq);
                else if (nome.StartsWith("PrimeiroAVotarMorre", StringComparison.OrdinalIgnoreCase)) amigos.Add(arq);
            }

            var msgs = new List<string>();
            if (meus.Count > 1) msgs.Add("Ha " + meus.Count + " copias do Prestigio Host Mods: " + string.Join(" ; ", meus));
            if (amigos.Count > 1) msgs.Add("Ha " + amigos.Count + " copias do mod do Chavinho: " + string.Join(" ; ", amigos));
            return string.Join(" | ", msgs);
        }
        catch { return ""; }
    }
}
