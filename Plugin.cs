using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using MenuMods.Core;
using MenuMods.Ui;
using UnityEngine;

namespace MenuMods;

// SoftDependency = carrega DEPOIS do mod do amigo, para o menu achar a DLL dele.
[BepInPlugin(Id, "Prestigio Host Mod", Versao)]
[BepInDependency("chip.primeiroavotarmorre", BepInDependency.DependencyFlags.SoftDependency)]
public class Plugin : BasePlugin
{
    public const string Id = "prestigio.hostmod";
    public const string Versao = "1.3.0";

    internal static ManualLogSource Logger;

    public override void Load()
    {
        Logger = Log;
        Log.LogInfo("Prestigio Host Mod v" + Versao + " iniciando...");

        // Cada etapa é isolada: se uma falhar, as outras continuam e o erro vai para o log.
        try { Posicoes.Iniciar(Config);
        AvisoSala.Iniciar(Config);
        GerenciadorPrestigio.Iniciar(Config); }
        catch (Exception e) { Log.LogError("Erro ao montar a lista de mods: " + e); }

        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<PrestigioMenuUI>();
            var go = new GameObject("PrestigioMenuUI");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            go.AddComponent<PrestigioMenuUI>();
            Log.LogInfo("Interface criada.");
        }
        catch (Exception e) { Log.LogError("Erro ao criar a interface: " + e); }

        try { AcaoExpulsar.Aplicar(new Harmony(Id)); }
        catch (Exception e) { Log.LogError("Erro ao conectar a opção de expulsar: " + e); }

        Log.LogInfo("Prestigio Host Mod v" + Versao + " carregado!");
    }
}
