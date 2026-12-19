using BepInEx.Configuration;

namespace MenuMods.Ui;

/// <summary>
/// Posições e tamanhos dos elementos. Dá para editar no arquivo
/// BepInEx/config/prestigio.hostmod.cfg (feche o jogo antes). Medidas em uma tela virtual de 1080 de altura.
/// </summary>
internal static class Posicoes
{
    public static ConfigEntry<float> LogoMenuLargura;
    public static ConfigEntry<float> LogoMenuY;
    public static ConfigEntry<float> LogoLobbyLargura;
    public static ConfigEntry<float> LogoLobbyY;
    public static ConfigEntry<float> SocialTamanho;
    public static ConfigEntry<float> SocialDistanciaDireita;
    public static ConfigEntry<float> SocialY;
    public static ConfigEntry<float> ModsX;
    public static ConfigEntry<float> ModsY;
    public static ConfigEntry<float> ModsLargura;
    public static ConfigEntry<bool> MostrarSelo;

    public static void Iniciar(ConfigFile c)
    {
        const string sec = "Posicoes";
        LogoMenuLargura = c.Bind(sec, "LogoMenu_Largura", 520f, "Largura da logo no menu inicial");
        LogoMenuY = c.Bind(sec, "LogoMenu_Y", 8f, "Distância do topo da tela (logo do menu inicial, centralizada)");
        LogoLobbyLargura = c.Bind(sec, "LogoLobby_Largura", 240f, "Largura da logo no lobby");
        LogoLobbyY = c.Bind(sec, "LogoLobby_Y", 4f, "Distância do topo da tela (logo do lobby, centralizada)");
        SocialTamanho = c.Bind(sec, "Social_Tamanho", 64f, "Tamanho do botão Social");
        SocialDistanciaDireita = c.Bind(sec, "Social_DistanciaDaDireita", 24f, "Distância da borda direita da tela");
        SocialY = c.Bind(sec, "Social_Y", 150f, "Distância do topo da tela");
        ModsX = c.Bind(sec, "Mods_X", 20f, "Distância da borda esquerda (botão Mods do host)");
        ModsY = c.Bind(sec, "Mods_Y", 14f, "Distância do topo (botão Mods do host)");
        ModsLargura = c.Bind(sec, "Mods_Largura", 190f, "Largura do botão Mods");
        MostrarSelo = c.Bind("Geral", "MostrarSelo", true, "Mostra um texto pequeno no canto da tela com a versão do mod (ajuda a achar problemas)");
    }
}
