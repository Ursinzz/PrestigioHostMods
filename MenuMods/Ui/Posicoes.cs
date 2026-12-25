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
    public static ConfigEntry<float> LogoMenuDeslocX;
    public static ConfigEntry<float> LogoLobbyLargura;
    public static ConfigEntry<float> LogoLobbyY;
    public static ConfigEntry<float> SocialTamanho;
    public static ConfigEntry<float> SocialDistanciaDireita;
    public static ConfigEntry<float> SocialY;
    public static ConfigEntry<float> SocialPartidaX;
    public static ConfigEntry<float> SocialPartidaY;
    public static ConfigEntry<float> ModsX;
    public static ConfigEntry<float> ModsY;
    public static ConfigEntry<float> ModsLargura;
    public static ConfigEntry<float> EscalaCelular;
    public static ConfigEntry<float> ContaLargura;
    public static ConfigEntry<float> ContaAltura;
    public static ConfigEntry<float> ContaEspaco;
    public static ConfigEntry<bool> MostrarSelo;

    public static void Iniciar(ConfigFile c)
    {
        const string sec = "Layout";
        LogoMenuLargura = c.Bind(sec, "LogoMenu_Largura", 480f, "Largura da logo no menu inicial");
        LogoMenuY = c.Bind(sec, "LogoMenu_Y", 60f, "Distância do topo da tela (logo do menu inicial). Aumente para descer.");
        LogoMenuDeslocX = c.Bind(sec, "LogoMenu_DeslocamentoX", 110f, "Quanto a logo do menu inicial anda para a DIREITA a partir do centro (negativo = esquerda)");
        LogoLobbyLargura = c.Bind(sec, "LogoLobby_Largura", 240f, "Largura da logo no lobby");
        LogoLobbyY = c.Bind(sec, "LogoLobby_Y", 4f, "Distância do topo da tela (logo do lobby, centralizada)");
        SocialTamanho = c.Bind(sec, "Social_Tamanho_Grande", 112f, "Tamanho do botão Social");
        SocialDistanciaDireita = c.Bind(sec, "Social_DistanciaDaDireita", 24f, "Menu inicial e lobby: distância da borda direita da tela");
        SocialY = c.Bind(sec, "Social_Y", 150f, "Menu inicial e lobby: distância do topo da tela");
        SocialPartidaX = c.Bind(sec, "SocialPartida_X", 20f, "Durante a partida: distância da borda esquerda");
        SocialPartidaY = c.Bind(sec, "SocialPartida_Y", 420f, "Durante a partida: distância do topo");
        ModsX = c.Bind(sec, "Mods_X", 20f, "Distância da borda esquerda (botão Mods do host)");
        ModsY = c.Bind(sec, "Mods_Y", 14f, "Distância do topo (botão Mods do host)");
        ModsLargura = c.Bind(sec, "Mods_Largura", 190f, "Largura do botão Mods");
        EscalaCelular = c.Bind(sec, "Escala_Celular", 1.5f, "Aumenta toda a interface quando o jogo roda em celular (1.0 = igual ao PC)");
        ContaLargura = c.Bind(sec, "Conta_Largura", 150f, "Largura do botão Conectar Conta");
        ContaAltura = c.Bind(sec, "Conta_Altura", 44f, "Altura do botão Conectar Conta");
        ContaEspaco = c.Bind(sec, "Conta_Espaco", 10f, "Espaço entre o botão Social e o Conectar Conta");
        MostrarSelo = c.Bind("Geral", "MostrarSelo", false, "Mostra um texto pequeno no canto da tela com a versão do mod (ajuda a achar problemas)");
    }
}
