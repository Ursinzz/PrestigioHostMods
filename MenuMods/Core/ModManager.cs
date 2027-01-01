using System.Collections.Generic;
using BepInEx.Configuration;

namespace MenuMods.Core;

internal static class GerenciadorPrestigio
{
    public static readonly List<IMod> Mods = new();
    private static readonly Dictionary<string, ConfigEntry<bool>> _config = new();

    public static void Iniciar(ConfigFile config)
    {
        // ============================================================
        //  LISTA DE MODS DO PACOTE  (para adicionar um mod novo, copie
        //  uma linha "Registrar(...)")
        // ============================================================

        Registrar(config, new ModPrimeiroAVotar());

        Registrar(config, new ToggleViaMetodoMod(
            id: "tudo-meta",
            nome: "Tudo Meta",
            descricao: "O host ganha o poder Meta (virar outro jogador) em qualquer cargo: engenheiro, detetive, tripulante...",
            autor: "Chavinho",
            icone: "meta",
            assembly: "TudoMeta",
            tipo: "MetaVibora.TudoMeta",
            metodo: "Toggle"));

        Registrar(config, new ModoAlienigena());

        Registrar(config, new ModVerity());

        Registrar(config, new ModVisaoX());
    }

    private static void Registrar(ConfigFile config, IMod mod)
    {
        Mods.Add(mod);
        // Padrão: DESLIGADO. O host liga o que quiser no menu.
        _config[mod.Id] = config.Bind("Mods", mod.Id, false, $"Liga/desliga: {mod.Nome}");
    }

    public static bool EstaLigado(IMod mod) => _config[mod.Id].Value;

    public static void Mudar(IMod mod, bool ligado)
    {
        _config[mod.Id].Value = ligado;   // salva no arquivo de config
        mod.Definir(ligado);
    }

    /// <summary>Reaplica o que o host escolheu (chamado ao entrar no lobby).</summary>
    public static void AplicarTodos()
    {
        foreach (var m in Mods) m.Definir(_config[m.Id].Value);
    }
}
