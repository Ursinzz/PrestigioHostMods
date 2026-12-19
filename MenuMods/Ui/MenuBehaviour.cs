using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using MenuMods.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MenuMods.Ui;

/// <summary>
/// Componente mínimo que o Unity chama todo frame. Toda a lógica fica em PainelPrestigio
/// (classe comum), para não depender de recursos delicados de classes injetadas no jogo.
/// </summary>
public class PrestigioMenuUI : MonoBehaviour
{
    public PrestigioMenuUI(IntPtr ptr) : base(ptr) { }

    public void Update() { PainelPrestigio.AoAtualizar(); }

    public void OnGUI() { PainelPrestigio.AoDesenhar(); }
}

/// <summary>
/// Interface do Prestigio Host Mods:
///  - menu inicial: logo + botão Social
///  - lobby: logo pequena + botão Social + botão Mods (só host)
///  - partida: botão Social
/// Cada parte é protegida: se uma falhar, as outras continuam e o último erro aparece na tela.
/// </summary>
internal static class PainelPrestigio
{
    // ---------- cores ----------
    private static readonly Color Dourado = new Color(1f, 0.82f, 0.25f, 1f);
    private static readonly Color DouradoSuave = new Color(1f, 0.82f, 0.25f, 0.40f);
    private static readonly Color FundoPainel = new Color(0.07f, 0.08f, 0.13f, 0.96f);
    private static readonly Color FundoCard = new Color(0.13f, 0.15f, 0.23f, 1f);
    private static readonly Color Sombra = new Color(0f, 0f, 0f, 0.35f);
    private static readonly Color CinzaTrilho = new Color(0.32f, 0.35f, 0.45f, 1f);
    private static readonly Color Verde = new Color(0.20f, 0.80f, 0.40f, 1f);
    private static readonly Color TextoEscuro = new Color(0.10f, 0.08f, 0.02f, 1f);

    // ---------- estado ----------
    private static bool _aberto;           // painel de mods
    private static bool _perfilAberto;     // painel de perfis
    private static bool _estavaNoLobby;
    private static bool _imagensCarregadas;

    private static string _cena = "";
    private static bool _noLobby;
    private static bool _emSala;
    private static bool _souHost;
    private static int _contexto;          // 0 nada, 1 menu inicial, 2 lobby, 3 partida

    private static int _frameDoTick = -1;
    private static int _chamadasUpdate;
    private static int _chamadasGui;
    private static string _ultimoErro = "";
    private static bool _arredondadoOk = true;
    private static readonly HashSet<string> _errosLogados = new();

    // ---------- estilos de texto ----------
    private static bool _estilosPreparados;
    private static GUIStyle _sTitulo, _sNome, _sDesc, _sPequeno, _sBadgeEscuro, _sBadgeClaro;

    private static float V(ConfigEntry<float> e, float padrao) => e != null ? e.Value : padrao;
    private static bool VB(ConfigEntry<bool> e, bool padrao) => e != null ? e.Value : padrao;

    private static void Erro(string onde, Exception ex)
    {
        _ultimoErro = onde + ": " + ex.GetType().Name + " - " + ex.Message;
        if (_errosLogados.Add(onde))
            Plugin.Logger.LogError("[" + onde + "] " + ex.GetType().Name + ": " + ex.Message);
    }

    // ---------- leituras do jogo (isoladas para não derrubar o resto) ----------

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LerNoLobby() => LobbyBehaviour.Instance != null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LerSouHost()
    {
        var c = AmongUsClient.Instance;
        return c != null && c.AmHost;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool LerEmSala()
    {
        var gd = GameData.Instance;
        return gd != null && gd.AllPlayers != null && gd.AllPlayers.Count > 0;
    }

    // ---------- chamados pelo Unity ----------

    public static void AoAtualizar()
    {
        _chamadasUpdate++;
        if (_chamadasUpdate == 1) Plugin.Logger.LogInfo("Update da interface esta rodando.");
        Tick();
    }

    public static void AoDesenhar()
    {
        _chamadasGui++;
        if (_chamadasGui == 1) Plugin.Logger.LogInfo("OnGUI da interface esta rodando.");
        try
        {
            Tick();
            Desenhar();
        }
        catch (Exception e) { Erro("OnGUI", e); }
    }

    /// <summary>Lógica que roda uma vez por frame (chamada pelo Update e também pelo OnGUI).</summary>
    private static void Tick()
    {
        int frame = Time.frameCount;
        if (frame == _frameDoTick) return;
        _frameDoTick = frame;

        try
        {
            string cena = SceneManager.GetActiveScene().name;
            if (cena != _cena)
            {
                _cena = cena;
                Plugin.Logger.LogInfo("Cena atual: " + cena);
            }
        }
        catch (Exception e) { Erro("Cena", e); }

        try { _noLobby = LerNoLobby(); } catch (Exception e) { _noLobby = false; Erro("Lobby", e); }
        try { _emSala = LerEmSala(); } catch (Exception e) { _emSala = false; Erro("Sala", e); }
        try { _souHost = _noLobby && LerSouHost(); } catch (Exception e) { _souHost = false; Erro("Host", e); }

        bool menuInicial = _cena.IndexOf("menu", StringComparison.OrdinalIgnoreCase) >= 0;
        int contexto = menuInicial ? 1 : (_noLobby ? 2 : (_emSala ? 3 : 0));
        if (contexto != _contexto)
        {
            _contexto = contexto;
            _perfilAberto = false;
            _aberto = false;
        }

        try { AcaoExpulsar.Processar(); } catch (Exception e) { Erro("Expulsar", e); }
        try { AvisoSala.Processar(_noLobby, _souHost); } catch (Exception e) { Erro("Aviso", e); }

        try
        {
            if (_noLobby && !_estavaNoLobby) GerenciadorPrestigio.AplicarTodos();   // novo lobby: reaplica as escolhas
            _estavaNoLobby = _noLobby;
        }
        catch (Exception e) { Erro("Aplicar", e); }
    }

    // ---------- ferramentas de desenho ----------

    private static void PrepararEstilos()
    {
        if (_estilosPreparados) return;
        _estilosPreparados = true;
        try
        {
            _sTitulo = Estilo(24, FontStyle.Bold, TextAnchor.MiddleLeft, Dourado, false);
            _sNome = Estilo(20, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white, false);
            _sDesc = Estilo(14, FontStyle.Normal, TextAnchor.UpperLeft, new Color(0.72f, 0.75f, 0.85f, 1f), true);
            _sPequeno = Estilo(13, FontStyle.Normal, TextAnchor.MiddleLeft, new Color(0.62f, 0.66f, 0.78f, 1f), false);
            _sBadgeEscuro = Estilo(15, FontStyle.Bold, TextAnchor.MiddleCenter, TextoEscuro, false);
            _sBadgeClaro = Estilo(14, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.85f, 0.88f, 0.95f, 1f), false);
        }
        catch (Exception e) { Erro("Estilos", e); }
    }

    private static GUIStyle Estilo(int tamanho, FontStyle fonte, TextAnchor alinhamento, Color cor, bool quebra)
    {
        var s = new GUIStyle(GUI.skin.label);
        s.fontSize = tamanho;
        s.fontStyle = fonte;
        s.alignment = alinhamento;
        s.wordWrap = quebra;
        s.normal.textColor = cor;
        return s;
    }

    private static void Texto(Rect r, string texto, GUIStyle estilo)
    {
        if (estilo != null) GUI.Label(r, texto, estilo);
        else GUI.Label(r, texto);
    }

    /// <summary>Retângulo colorido com cantos arredondados (se o jogo não deixar, desenha reto).</summary>
    private static void Retangulo(Rect r, Color cor, float raio)
    {
        if (_arredondadoOk)
        {
            try
            {
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, cor, 0f, raio);
                return;
            }
            catch (Exception e) { _arredondadoOk = false; Erro("Arredondado", e); }
        }
        var antes = GUI.color;
        GUI.color = cor;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = antes;
    }

    /// <summary>Desenha uma imagem. Retorna false se não deu (para usar o plano B).</summary>
    private static bool Imagem(Texture2D tex, Rect r)
    {
        if (tex == null) return false;
        try
        {
            GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
            return true;
        }
        catch (Exception e) { Erro("DrawTexture", e); return false; }
    }

    /// <summary>Botão invisível por cima de uma área.</summary>
    private static bool Clique(Rect r)
    {
        try { return GUI.Button(r, "", GUIStyle.none); }
        catch (Exception e) { Erro("GUIStyle", e); return GUI.Button(r, ""); }
    }

    /// <summary>Botão de texto dourado (plano B quando a imagem não carrega).</summary>
    private static bool BotaoTexto(Rect r, string texto)
    {
        Retangulo(r, Dourado, 14f);
        Texto(r, texto, _sBadgeEscuro);
        return Clique(r);
    }

    /// <summary>Interruptor liga/desliga. Retorna o novo estado.</summary>
    private static bool Interruptor(Rect r, bool ligado, bool ativo)
    {
        Retangulo(r, ligado ? Verde : CinzaTrilho, r.height / 2f);
        float d = r.height - 8f;
        float x = ligado ? r.xMax - d - 4f : r.x + 4f;
        Retangulo(new Rect(x, r.y + 4f, d, d), Color.white, d / 2f);
        if (ativo && Clique(r)) return !ligado;
        return ligado;
    }

    private static void FundoDoPainel(Rect r, string titulo, string subtitulo)
    {
        Retangulo(new Rect(r.x + 5f, r.y + 7f, r.width, r.height), Sombra, 18f);
        Retangulo(r, FundoPainel, 18f);
        Texto(new Rect(r.x + 20f, r.y + 10f, r.width - 40f, 34f), titulo, _sTitulo);
        if (!string.IsNullOrEmpty(subtitulo))
            Texto(new Rect(r.x + 20f, r.y + 40f, r.width - 40f, 22f), subtitulo, _sPequeno);
        Retangulo(new Rect(r.x + 20f, r.y + 66f, r.width - 40f, 2f), DouradoSuave, 1f);
    }

    // ---------- desenho principal ----------

    private static void Desenhar()
    {
        if (!_imagensCarregadas)
        {
            _imagensCarregadas = true;
            try { Imagens.Carregar(); } catch (Exception e) { Erro("Imagens", e); }
        }

        // Escala para telas diferentes
        float s = Mathf.Max(0.75f, Screen.height / 1080f);
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float larguraTela = Screen.width / s;
        float alturaTela = Screen.height / s;

        GUI.skin.button.fontSize = 22;
        GUI.skin.box.fontSize = 20;
        GUI.skin.toggle.fontSize = 20;
        GUI.skin.label.fontSize = 14;
        GUI.skin.label.wordWrap = true;

        PrepararEstilos();

        if (VB(Posicoes.MostrarSelo, true)) DesenharSelo(alturaTela);

        try
        {
            switch (_contexto)
            {
                case 1: DesenharMenuInicial(larguraTela, alturaTela); break;
                case 2: DesenharLobby(larguraTela, alturaTela); break;
                case 3: DesenharPartida(larguraTela, alturaTela); break;
            }
        }
        catch (Exception e) { Erro("Contexto" + _contexto, e); }
    }

    private static string Marca(string estado) => estado ?? "?";

    private static void DesenharSelo(float alturaTela)
    {
        string txt = "Prestigio Host Mods v" + Plugin.Versao + " (build " + Plugin.Build + ")" +
                     " | cena: " + _cena +
                     " | lobby: " + (_noLobby ? "sim" : "nao") +
                     " | host: " + (_souHost ? "sim" : "nao") +
                     " | upd=" + _chamadasUpdate + " gui=" + _chamadasGui +
                     " | imagens: logo=" + Marca(Imagens.EstadoLogo) + " social=" + Marca(Imagens.EstadoSocial) +
                     " mods=" + Marca(Imagens.EstadoMods) + " icone=" + Marca(Imagens.EstadoIcone) +
                     (Plugin.AvisoCopias.Length > 0 ? " | ATENCAO: copias duplicadas do mod (veja o log)" : "");
        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.Label(new Rect(10f, alturaTela - 56f, 1700f, 24f), txt);

        string erro = _ultimoErro;
        if (Imagens.Detalhes.Length > 0) erro = (erro.Length > 0 ? erro + " || " : "") + Imagens.Detalhes;
        if (erro.Length > 0)
        {
            if (erro.Length > 220) erro = erro.Substring(0, 220);
            GUI.color = new Color(1f, 0.45f, 0.45f, 1f);
            GUI.Label(new Rect(10f, alturaTela - 30f, 1700f, 24f), "ERRO " + erro);
        }
        GUI.color = Color.white;
    }

    private static void DesenharLogo(float larguraTela, float largura, float y, float deslocX)
    {
        float x = (larguraTela - largura) / 2f + deslocX;
        var tex = Imagens.Logo;
        if (tex != null)
        {
            float h = largura * tex.height / tex.width;
            if (Imagem(tex, new Rect(x, y, largura, h))) return;
        }
        Texto(new Rect(x, y, largura, 34f), "PRESTIGIO HOST MODS", _sTitulo);   // plano B
    }

    private static void DesenharMenuInicial(float larguraTela, float alturaTela)
    {
        DesenharLogo(larguraTela, V(Posicoes.LogoMenuLargura, 480f), V(Posicoes.LogoMenuY, 60f), V(Posicoes.LogoMenuDeslocX, 110f));
        DesenharSocial(larguraTela, alturaTela, false);
    }

    private static void DesenharLobby(float larguraTela, float alturaTela)
    {
        try { DesenharLogo(larguraTela, V(Posicoes.LogoLobbyLargura, 240f), V(Posicoes.LogoLobbyY, 4f), 0f); }
        catch (Exception e) { Erro("LogoLobby", e); }

        DesenharSocial(larguraTela, alturaTela, false);

        if (_souHost)
        {
            try { DesenharPainelMods(); }
            catch (Exception e) { Erro("PainelMods", e); }
        }
    }

    private static void DesenharPartida(float larguraTela, float alturaTela)
    {
        DesenharSocial(larguraTela, alturaTela, true);
    }

    // ---------- botão Social + painel de perfis ----------

    private static void DesenharSocial(float larguraTela, float alturaTela, bool partida)
    {
        float tam = V(Posicoes.SocialTamanho, 72f);
        float x = partida ? V(Posicoes.SocialPartidaX, 20f) : larguraTela - tam - V(Posicoes.SocialDistanciaDireita, 24f);
        float y = partida ? V(Posicoes.SocialPartidaY, 420f) : V(Posicoes.SocialY, 150f);

        try
        {
            var r = new Rect(x, y, tam, tam);
            bool clicou = Imagem(Imagens.Social, r) ? Clique(r) : BotaoTexto(r, "Social");
            if (clicou) _perfilAberto = !_perfilAberto;
        }
        catch (Exception e) { Erro("BotaoSocial", e); }

        if (_perfilAberto)
        {
            try { DesenharPerfis(larguraTela, alturaTela, x, y, tam, partida); }
            catch (Exception e) { Erro("Perfis", e); }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void DesenharPerfis(float larguraTela, float alturaTela, float xBotao, float yBotao, float tam, bool partida)
    {
        var gd = GameData.Instance;
        int n = (gd != null && gd.AllPlayers != null) ? gd.AllPlayers.Count : 0;

        const float largura = 520f;
        const float linha = 64f;
        float altura = 86f + Mathf.Max(1, n) * linha + 12f;

        float px = partida ? xBotao + tam + 12f : larguraTela - largura - 20f;
        float py = partida ? yBotao : yBotao + tam + 12f;
        py = Mathf.Min(py, alturaTela - altura - 70f);
        py = Mathf.Max(py, 10f);
        var painel = new Rect(px, py, largura, altura);

        string sub = n > 0 ? n + (n == 1 ? " jogador na sala" : " jogadores na sala") : "Você ainda não está em uma sala";
        FundoDoPainel(painel, "Perfis", sub);

        float y = painel.y + 80f;
        if (n == 0)
        {
            Texto(new Rect(painel.x + 20f, y, painel.width - 40f, 40f), "Entre em uma sala para ver o nível e o perfil de cada jogador.", _sDesc);
            return;
        }

        for (int i = 0; i < n; i++)
        {
            var p = gd.AllPlayers[i];
            if (p == null || p.Disconnected) continue;

            var card = new Rect(painel.x + 14f, y, painel.width - 28f, linha - 8f);
            Retangulo(card, FundoCard, 12f);

            // Quadradinho com a cor do jogador
            Color cor = Color.gray;
            try
            {
                int idx = p.DefaultOutfit.ColorId;
                if (idx >= 0 && idx < Palette.PlayerColors.Length) cor = Palette.PlayerColors[idx];
            }
            catch { }
            Retangulo(new Rect(card.x + 10f, card.y + 10f, 36f, 36f), cor, 10f);

            string nome = string.IsNullOrEmpty(p.PlayerName) ? "?" : p.PlayerName;
            bool euMesmo = PlayerControl.LocalPlayer != null && p.PlayerId == PlayerControl.LocalPlayer.PlayerId;
            Texto(new Rect(card.x + 58f, card.y + 6f, card.width - 230f, 26f), nome, _sNome);
            Texto(new Rect(card.x + 58f, card.y + 30f, card.width - 230f, 20f), euMesmo ? "você" : "jogador", _sPequeno);

            // Nível da conta do Among Us (o jogo compartilha isso com todos na sala)
            string nivel = "Nv. ?";
            try { nivel = "Nv. " + (p.PlayerLevel + 1); } catch { }

            var pilulaNivel = new Rect(card.xMax - 160f, card.y + 14f, 70f, 28f);
            Retangulo(pilulaNivel, Dourado, 14f);
            Texto(pilulaNivel, nivel, _sBadgeEscuro);

            var pilulaId = new Rect(card.xMax - 82f, card.y + 14f, 72f, 28f);
            Retangulo(pilulaId, CinzaTrilho, 14f);
            Texto(pilulaId, "sem id", _sBadgeClaro);   // ID/tag do mod vêm na próxima etapa

            y += linha;
        }
    }

    // ---------- botão Mods + painel de mods (host) ----------

    private static void DesenharPainelMods()
    {
        float bx = V(Posicoes.ModsX, 20f);
        float by = V(Posicoes.ModsY, 14f);
        float bl = V(Posicoes.ModsLargura, 190f);
        var tex = Imagens.BotaoMods;
        float ba = tex != null ? bl * tex.height / tex.width : 46f;
        var rBotao = new Rect(bx, by, bl, ba);

        bool clicou = Imagem(tex, rBotao) ? Clique(rBotao) : BotaoTexto(rBotao, _aberto ? "FECHAR" : "MODS");
        if (clicou) _aberto = !_aberto;

        if (!_aberto) return;

        int n = GerenciadorPrestigio.Mods.Count;
        const float linha = 108f;
        float altura = 86f + n * linha + 34f;
        var painel = new Rect(bx, by + ba + 10f, 560f, altura);
        FundoDoPainel(painel, "Prestigio Host Mods", "Só você, o host, vê este menu");

        float y = painel.y + 80f;
        foreach (var mod in GerenciadorPrestigio.Mods)
        {
            bool disponivel = mod.Disponivel;
            var card = new Rect(painel.x + 14f, y, painel.width - 28f, linha - 10f);
            Retangulo(card, FundoCard, 14f);

            float xTexto = card.x + 14f;
            var icone = Imagens.Icone(mod.Icone);
            if (icone != null && Imagem(icone, new Rect(card.x + 10f, card.y + 9f, 80f, 80f)))
                xTexto = card.x + 102f;

            float larguraTexto = card.xMax - xTexto - 84f;
            Texto(new Rect(xTexto, card.y + 8f, larguraTexto, 28f), mod.Nome, _sNome);

            string desc = disponivel ? mod.Descricao : "DLL deste mod não foi encontrada na pasta plugins.";
            Texto(new Rect(xTexto, card.y + 36f, larguraTexto, 44f), desc, _sDesc);
            Texto(new Rect(xTexto, card.y + 76f, larguraTexto, 18f), "por " + mod.Autor, _sPequeno);

            bool atual = GerenciadorPrestigio.EstaLigado(mod);
            var rInterruptor = new Rect(card.xMax - 70f, card.y + card.height / 2f - 16f, 58f, 32f);
            bool novo = Interruptor(rInterruptor, atual, disponivel);
            if (novo != atual) GerenciadorPrestigio.Mudar(mod, novo);

            y += linha;
        }

        Texto(new Rect(painel.x + 20f, painel.yMax - 30f, painel.width - 40f, 20f), "Os mods começam desligados. Sua escolha fica salva.", _sPequeno);
    }
}
