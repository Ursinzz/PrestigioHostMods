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
    public const string Versao = "1.1.0";

    internal static ManualLogSource Logger;

    public override void Load()
    {
        Logger = Log;

        GerenciadorPrestigio.Iniciar(Config);
        AcaoExpulsar.Aplicar(new Harmony(Id));

        ClassInjector.RegisterTypeInIl2Cpp<PrestigioMenuUI>();
        var go = new GameObject("MenuModsUI");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<PrestigioMenuUI>();

        Log.LogInfo("Prestigio Host Mod v" + Versao + " carregado!");
    }
}
