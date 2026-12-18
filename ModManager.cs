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
        //  um bloco "Registrar(...)" e ajuste os textos)
        // ============================================================

        Registrar(config, new ReflectionToggleMod(
            id: "primeiro-a-votar-morre",
            nome: "Primeiro a Votar Morre",
            descricao: "Na reunião, o primeiro jogador a votar morre.",
            autor: "Chavinho",
            assembly: "PrimeiroAVotarMorre",
            tipo: "PrimeiroAVotarMorre.Plugin",
            membro: "Ativado"));

        Registrar(config, new OpcaoSimples(
            id: "primeiro-votar-expulsar",
            nome: "- Expulsar quem votar primeiro",
            descricao: "Avisa no chat, tenta matar e expulsa a pessoa da sala depois de 2 segundos.",
            autor: "Prestigio"));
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
