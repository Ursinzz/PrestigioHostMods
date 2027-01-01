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
///
/// IMPORTANTE: o Among Us "corta" do seu código muitas funções de desenho do Unity.
/// Por isso aqui só usamos GUI.Box / GUI.Label / GUI.Button (versões simples) e trocamos o
/// fundo do estilo "box" para desenhar imagens e retângulos arredondados.
/// </summary>
internal static class PainelPrestigio
{
    // ---------- cores ----------
    // Paleta "estilo Among Us" (contorno preto grosso, cores de jogo, nada de painel genérico)
    private static readonly Color Dourado = new Color(0.97f, 0.78f, 0.12f, 1f);
    private static readonly Color DouradoSuave = new Color(0.97f, 0.78f, 0.12f, 0.40f);
    private static readonly Color FundoPainel = new Color(0.08f, 0.09f, 0.12f, 0.97f);
    private static readonly Color FundoCard = new Color(0.17f, 0.18f, 0.22f, 1f);
    private static readonly Color Sombra = new Color(0f, 0f, 0f, 0.4f);
    private static readonly Color CinzaTrilho = new Color(0.32f, 0.35f, 0.45f, 1f);
    private static readonly Color Verde = new Color(0.30f, 0.83f, 0.46f, 1f);
    private static readonly Color Vermelho = new Color(0.86f, 0.15f, 0.18f, 1f);
    private static readonly Color Ciano = new Color(0.36f, 0.86f, 0.94f, 1f);
    private static readonly Color Contorno = new Color(0.07f, 0.07f, 0.08f, 1f);   // contorno preto do jogo
    private static readonly Color TextoEscuro = new Color(0.08f, 0.06f, 0.0f, 1f);
    private static readonly Color TextoBranco = new Color(0.96f, 0.97f, 1.00f, 1f);
    private static readonly Color TextoCinza = new Color(0.68f, 0.71f, 0.76f, 1f);

    // ---------- estado ----------
    private static bool _aberto;           // painel de mods
    private static bool _configAberto;     // painel de configurações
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
    private static readonly HashSet<string> _errosLogados = new();

    // ---------- estado do desenho ----------
    private static Texture2D _fundoAtual;
    private static int _bordaAtual = -1;
    private static bool _fundoOk = true;           // conseguimos trocar o fundo do estilo "box"
    private static bool _textoAvancadoOk = true;   // conseguimos mudar negrito/alinhamento
    private static bool _plataformaLida;
    private static bool _celular;
    private static int _modoImagem;                // 0 = fundo de estilo, 1 = DrawTexture, 2 = nenhum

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
            _configAberto = false;
            _mapaXAberto = false;
            if (contexto == 3) VisaoX.ReiniciarLimites();
        }

        try { AcaoExpulsar.Processar(); } catch (Exception e) { Erro("Expulsar", e); }
        try { AvisoSala.Processar(_noLobby, _souHost); } catch (Exception e) { Erro("Aviso", e); }
        try { AlienInfeccao.Processar(_noLobby); } catch (Exception e) { Erro("AlienInfeccao", e); }
        try { Verity.Processar(); } catch (Exception e) { Erro("Verity", e); }

        try
        {
            if (_noLobby && !_estavaNoLobby) GerenciadorPrestigio.AplicarTodos();   // novo lobby: reaplica as escolhas
            _estavaNoLobby = _noLobby;
        }
        catch (Exception e) { Erro("Aplicar", e); }
    }

    // ============================================================
    //  FERRAMENTAS DE DESENHO (só usam funções simples do GUI)
    // ============================================================

    /// <summary>Troca a imagem de fundo (e a borda) do estilo "box" do jogo.</summary>
    private static void DefinirFundo(Texture2D tex, int borda)
    {
        var box = GUI.skin.box;
        if (!ReferenceEquals(_fundoAtual, tex))
        {
            box.normal.background = tex;
            _fundoAtual = tex;
        }
        if (_bordaAtual != borda)
        {
            var b = box.border;
            b.left = borda;
            b.right = borda;
            b.top = borda;
            b.bottom = borda;
            _bordaAtual = borda;
        }
    }

    /// <summary>Retângulo colorido com cantos arredondados.</summary>
    private static void Retangulo(Rect r, Color cor, float raio)
    {
        var antes = GUI.color;
        GUI.color = cor;
        try
        {
            if (_fundoOk)
            {
                float menor = Mathf.Min(r.width, r.height);
                bool pequeno = menor < 44f || raio <= 14f;
                var tex = pequeno ? Imagens.RedondoPequeno : Imagens.RedondoGrande;
                int raioTex = pequeno ? 14 : 20;
                if (tex != null)
                {
                    int borda = (int)Mathf.Min(raioTex, Mathf.Floor(menor / 2f));
                    DefinirFundo(tex, Mathf.Max(1, borda));
                }
            }
            GUI.Box(r, "");
        }
        catch (Exception e)
        {
            _fundoOk = false;
            Erro("Fundo", e);
            try { GUI.Box(r, ""); } catch { }
        }
        finally { GUI.color = antes; }
    }

    /// <summary>Moldura "estilo jogo" atrás de um botão com imagem: placa escura, contorno preto
    /// grosso, um friso colorido (dourado/ciano) e a faixa brilhosa diagonal por cima.</summary>
    private static void MolduraDeBotao(Rect areaDaImagem, Color corDoFriso, float margem = 9f)
    {
        var r = new Rect(areaDaImagem.x - margem, areaDaImagem.y - margem,
                          areaDaImagem.width + margem * 2f, areaDaImagem.height + margem * 2f);
        Retangulo(r, Contorno, 18f);
        Retangulo(new Rect(r.x + 3f, r.y + 3f, r.width - 6f, r.height - 6f), corDoFriso, 16f);
        Retangulo(new Rect(r.x + 7f, r.y + 7f, r.width - 14f, r.height - 14f), FundoCard, 13f);
        FaixaDiagonal(r);
    }

    /// <summary>Um "feijãozinho" na cor do jogador (corpo + cabeça + viseira), em vez de um quadrado liso.</summary>
    private static void DesenharFeijao(Rect r, Color cor)
    {
        // corpo (parte de baixo, mais largo)
        RetanguloComContorno(new Rect(r.x, r.y + r.height * 0.32f, r.width, r.height * 0.68f), cor, r.width * 0.42f, 2f);
        // cabeça (parte de cima, um pouco mais estreita)
        float largCabeca = r.width * 0.86f;
        RetanguloComContorno(new Rect(r.x + (r.width - largCabeca) / 2f, r.y, largCabeca, r.height * 0.52f), cor, largCabeca * 0.46f, 2f);
        // viseira
        float vL = r.width * 0.62f, vA = r.height * 0.22f;
        RetanguloComContorno(new Rect(r.x + r.width * 0.42f, r.y + r.height * 0.12f, vL, vA), new Color(0.65f, 0.85f, 0.95f, 1f), vA * 0.5f, 1.5f);
    }

    /// <summary>Retângulo "estilo jogo": contorno preto grosso por fora, cor de preenchimento por dentro.</summary>
    private static void RetanguloComContorno(Rect r, Color cor, float raio, float espessura = 3f)
    {
        Retangulo(r, Contorno, raio);
        var interno = new Rect(r.x + espessura, r.y + espessura, r.width - espessura * 2f, r.height - espessura * 2f);
        Retangulo(interno, cor, Mathf.Max(2f, raio - espessura));
    }

    /// <summary>Faixa diagonal clara em cima do botão, como os botões do próprio jogo.</summary>
    private static void FaixaDiagonal(Rect r)
    {
        if (!_fundoOk) return;
        var matrizAntes = GUI.matrix;
        try
        {
            GUIUtility.RotateAroundPivot(-16f, new Vector2(r.x + r.width * 0.32f, r.y + r.height * 0.5f));
            var antes = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.22f);
            GUI.DrawTexture(new Rect(r.x - r.width * 0.08f, r.y - 2f, r.width * 0.32f, r.height + 4f), Texture2D.whiteTexture);
            GUI.color = antes;
        }
        catch (Exception e) { Erro("FaixaDiagonal", e); }
        finally { GUI.matrix = matrizAntes; }
    }

    /// <summary>Desenha uma imagem esticada para caber no retângulo. Retorna false se não deu.</summary>
    private static bool Imagem(Texture2D tex, Rect r)
    {
        if (tex == null) return false;

        if (_modoImagem == 0)
        {
            var antes = GUI.color;
            try
            {
                GUI.color = Color.white;
                DefinirFundo(tex, 0);
                GUI.Box(r, "");
                return true;
            }
            catch (Exception e) { _modoImagem = 1; Erro("ImagemFundo", e); }
            finally { GUI.color = antes; }
        }

        if (_modoImagem == 1)
        {
            try
            {
                GUI.DrawTexture(r, tex, ScaleMode.ScaleToFit, true);
                return true;
            }
            catch (Exception e) { _modoImagem = 2; Erro("DrawTexture", e); }
        }
        return false;
    }

    /// <summary>Calcula um retângulo que mantém a proporção da imagem, centralizado na área.</summary>
    private static Rect Caber(Texture2D tex, Rect area)
    {
        if (tex == null || tex.width <= 0 || tex.height <= 0) return area;
        float proporcao = (float)tex.width / tex.height;
        float w = area.width;
        float h = w / proporcao;
        if (h > area.height) { h = area.height; w = h * proporcao; }
        return new Rect(area.x + (area.width - w) / 2f, area.y + (area.height - h) / 2f, w, h);
    }

    /// <summary>Texto simples com tamanho/cor/alinhamento (usa o estilo "label" do jogo).</summary>
    private static void Texto(Rect r, string texto, int tamanho, bool negrito, TextAnchor alinhamento, Color cor, bool quebra)
    {
        var lbl = GUI.skin.label;
        lbl.fontSize = tamanho;
        lbl.wordWrap = quebra;
        if (_textoAvancadoOk)
        {
            try
            {
                lbl.fontStyle = negrito ? FontStyle.Bold : FontStyle.Normal;
                lbl.alignment = alinhamento;
            }
            catch (Exception e) { _textoAvancadoOk = false; Erro("TextoAvancado", e); }
        }
        var antes = GUI.color;
        GUI.color = cor;
        GUI.Label(r, texto);
        GUI.color = antes;
    }

    private static void Titulo(Rect r, string t) => Texto(r, t, 24, true, TextAnchor.MiddleLeft, Dourado, false);
    private static void Nome(Rect r, string t) => Texto(r, t, 20, true, TextAnchor.MiddleLeft, TextoBranco, false);
    private static void Descricao(Rect r, string t) => Texto(r, t, 14, false, TextAnchor.UpperLeft, TextoCinza, true);
    private static void Pequeno(Rect r, string t) => Texto(r, t, 13, false, TextAnchor.MiddleLeft, TextoCinza, false);
    private static void EtiquetaEscura(Rect r, string t) => Texto(r, t, 15, true, TextAnchor.MiddleCenter, TextoEscuro, false);
    private static void EtiquetaClara(Rect r, string t) => Texto(r, t, 14, true, TextAnchor.MiddleCenter, TextoBranco, false);

    /// <summary>Botão invisível por cima de uma área (tinta transparente = só o clique).</summary>
    private static bool Clique(Rect r)
    {
        var antes = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, 0f);
        bool clicou = GUI.Button(r, "");
        GUI.color = antes;
        return clicou;
    }

    /// <summary>Botão de texto dourado (plano B quando a imagem não carrega).</summary>
    private static bool BotaoTexto(Rect r, string texto)
    {
        RetanguloComContorno(r, Dourado, 14f);
        FaixaDiagonal(r);
        EtiquetaEscura(r, texto);
        return Clique(r);
    }

    /// <summary>Interruptor liga/desliga. Retorna o novo estado.</summary>
    private static bool Interruptor(Rect r, bool ligado, bool ativo)
    {
        RetanguloComContorno(r, ligado ? Verde : CinzaTrilho, r.height / 2f, 2.5f);
        float d = r.height - 10f;
        float x = ligado ? r.xMax - d - 5f : r.x + 5f;
        RetanguloComContorno(new Rect(x, r.y + 5f, d, d), Color.white, d / 2f, 2f);
        if (ativo && Clique(r)) return !ligado;
        return ligado;
    }

    private static void FundoDoPainel(Rect r, string titulo, string subtitulo)
    {
        Retangulo(new Rect(r.x + 5f, r.y + 7f, r.width, r.height), Sombra, 20f);
        RetanguloComContorno(r, FundoPainel, 20f, 3f);
        Titulo(new Rect(r.x + 20f, r.y + 10f, r.width - 40f, 34f), titulo);
        if (!string.IsNullOrEmpty(subtitulo))
            Pequeno(new Rect(r.x + 20f, r.y + 40f, r.width - 40f, 22f), subtitulo);
        Retangulo(new Rect(r.x + 20f, r.y + 66f, r.width - 40f, 3f), DouradoSuave, 1f);
    }

    // ============================================================
    //  DESENHO PRINCIPAL
    // ============================================================

    private static void Desenhar()
    {
        if (!_imagensCarregadas)
        {
            _imagensCarregadas = true;
            try { Imagens.Carregar(); } catch (Exception e) { Erro("Imagens", e); }
        }

        // Escala para telas diferentes
        float s = Mathf.Max(0.75f, Screen.height / 1080f) * EscalaDaPlataforma();
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float larguraTela = Screen.width / s;
        float alturaTela = Screen.height / s;

        GUI.skin.button.fontSize = 22;
        GUI.skin.box.fontSize = 20;

        // recomeça o cache do fundo a cada desenho
        _fundoAtual = null;
        _bordaAtual = -1;

        if (VB(Posicoes.MostrarSelo, true)) DesenharSelo(alturaTela);

        try
        {
            switch (_contexto)
            {
                case 1: DesenharMenuInicial(larguraTela, alturaTela); break;
                case 2: DesenharLobby(larguraTela, alturaTela); break;
                case 3: DesenharPartida(larguraTela, alturaTela); break;
            }

            try { Verity.Desenhar(larguraTela, alturaTela); } catch (Exception e) { Erro("VerityDesenho", e); }
        }
        catch (Exception e) { Erro("Contexto" + _contexto, e); }
    }

    /// <summary>1.0 no PC; maior no celular (botões e textos ficam legíveis com o dedo).</summary>
    private static float EscalaDaPlataforma()
    {
        if (!_plataformaLida)
        {
            _plataformaLida = true;
            try
            {
                var p = Application.platform;
                _celular = p == RuntimePlatform.Android || p == RuntimePlatform.IPhonePlayer;
            }
            catch (Exception e) { _celular = false; Erro("Plataforma", e); }
        }
        return _celular ? V(Posicoes.EscalaCelular, 1.5f) : 1f;
    }

    private static string Est(string estado) => estado ?? "?";

    private static void DesenharSelo(float alturaTela)
    {
        string txt = "Prestigio Host Mods v" + Plugin.Versao + " (build " + Plugin.Build + ")" +
                     " | cena: " + _cena +
                     " | lobby: " + (_noLobby ? "sim" : "nao") +
                     " | host: " + (_souHost ? "sim" : "nao") +
                     " | " + (_celular ? "celular" : "pc") + " | upd=" + _chamadasUpdate + " gui=" + _chamadasGui +
                     " | imagens: logo=" + Est(Imagens.EstadoLogo) + " social=" + Est(Imagens.EstadoSocial) +
                     " mods=" + Est(Imagens.EstadoMods) + " icone=" + Est(Imagens.EstadoIcone) + " fundo=" + Est(Imagens.EstadoRedondo) +
                     " | desenho: img=" + (_modoImagem == 0 ? "estilo" : (_modoImagem == 1 ? "textura" : "NENHUM")) +
                     " fundo=" + (_fundoOk ? "ok" : "falhou") + " texto=" + (_textoAvancadoOk ? "ok" : "basico") +
                     (Plugin.AvisoCopias.Length > 0 ? " | ATENCAO: copias duplicadas do mod (veja o log)" : "");
        Texto(new Rect(10f, alturaTela - 56f, 1800f, 24f), txt, 14, false, TextAnchor.UpperLeft, new Color(1f, 1f, 1f, 0.85f), false);

        string erro = _ultimoErro;
        if (Imagens.Detalhes.Length > 0) erro = (erro.Length > 0 ? erro + " || " : "") + Imagens.Detalhes;
        if (erro.Length > 0)
        {
            if (erro.Length > 230) erro = erro.Substring(0, 230);
            Texto(new Rect(10f, alturaTela - 30f, 1800f, 24f), "ERRO " + erro, 14, false, TextAnchor.UpperLeft, new Color(1f, 0.45f, 0.45f, 1f), false);
        }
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
        Titulo(new Rect(x, y, largura, 34f), "PRESTIGIO HOST MODS");   // plano B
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

    private static bool _mapaXAberto;

    private static void DesenharPartida(float larguraTela, float alturaTela)
    {
        DesenharSocial(larguraTela, alturaTela, true);

        var cliente = AmongUsClient.Instance;
        bool souHostAgora = cliente != null && cliente.AmHost;
        if (souHostAgora && VisaoX.Ativo)
        {
            try { DesenharMapaX(larguraTela, alturaTela); }
            catch (Exception e) { Erro("MapaX", e); }
        }
    }

    private static void DesenharMapaX(float larguraTela, float alturaTela)
    {
        var rBotao = new Rect(20f, 420f, 150f, 46f);
        bool clicou = BotaoTexto(rBotao, _mapaXAberto ? "FECHAR MAPA-X" : "MAPA-X");
        if (clicou) _mapaXAberto = !_mapaXAberto;
        if (!_mapaXAberto) return;

        float ladoRadar = 320f;
        var painel = new Rect(20f, rBotao.yMax + 10f, ladoRadar + 28f, ladoRadar + 86f);
        FundoDoPainel(painel, "Mapa-X", "Radar próprio — não é o mapa oficial do jogo");

        var radar = new Rect(painel.x + 14f, painel.y + 76f, ladoRadar, ladoRadar);
        RetanguloComContorno(radar, new Color(0.10f, 0.11f, 0.15f, 1f), 10f, 3f);

        var pontos = VisaoX.ColetarPontos();
        foreach (var pt in pontos)
        {
            float px = radar.x + pt.PosicaoRelativa.x * radar.width;
            float py = radar.y + (1f - pt.PosicaoRelativa.y) * radar.height;   // eixo Y do jogo é invertido na tela
            float tam = pt.Vivo ? 16f : 11f;
            var rPonto = new Rect(px - tam / 2f, py - tam / 2f, tam, tam);

            if (pt.Vivo) RetanguloComContorno(rPonto, pt.Cor, tam / 2f, 1.5f);
            else
            {
                var antes = GUI.color;
                GUI.color = new Color(pt.Cor.r, pt.Cor.g, pt.Cor.b, 0.45f);
                GUI.DrawTexture(rPonto, Texture2D.whiteTexture);
                GUI.color = antes;
            }
        }
    }

    // ---------- botão Social + painel de perfis ----------

    private static void DesenharSocial(float larguraTela, float alturaTela, bool partida)
    {
        float tam = V(Posicoes.SocialTamanho, 112f);
        float x = partida ? V(Posicoes.SocialPartidaX, 20f) : larguraTela - tam - V(Posicoes.SocialDistanciaDireita, 24f);
        float y = partida ? V(Posicoes.SocialPartidaY, 420f) : V(Posicoes.SocialY, 150f);

        try
        {
            var area = new Rect(x, y, tam, tam);
            MolduraDeBotao(area, Ciano);
            bool clicou = Imagem(Imagens.Social, Caber(Imagens.Social, area)) ? Clique(area) : BotaoTexto(area, "Social");
            if (clicou) _perfilAberto = !_perfilAberto;
        }
        catch (Exception e) { Erro("BotaoSocial", e); }

        // Botão quadrado cinza "Conectar Conta", logo abaixo do botão Social
        try
        {
            float largura = V(Posicoes.ContaLargura, 150f);
            float altura = V(Posicoes.ContaAltura, 44f);
            float espaco = V(Posicoes.ContaEspaco, 10f);
            float cx = x + (tam - largura) / 2f;
            float cy = y + tam + espaco;
            var rConta = new Rect(cx, cy, largura, altura);
            Retangulo(rConta, CinzaTrilho, 10f);
            EtiquetaClara(rConta, "Conectar Conta");
            if (Clique(rConta))
            {
                try { Application.OpenURL("https://accounts.innersloth.com/"); }
                catch (Exception e) { Erro("AbrirConta", e); }
            }
        }
        catch (Exception e) { Erro("BotaoConta", e); }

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
            Descricao(new Rect(painel.x + 20f, y, painel.width - 40f, 40f), "Entre em uma sala para ver o nível e o perfil de cada jogador.");
            return;
        }

        for (int i = 0; i < n; i++)
        {
            var p = gd.AllPlayers[i];
            if (p == null || p.Disconnected) continue;

            var card = new Rect(painel.x + 14f, y, painel.width - 28f, linha - 8f);
            RetanguloComContorno(card, FundoCard, 14f, 2.5f);

            // "Feijão" na cor do jogador, em vez de um quadradinho liso
            Color cor = Color.gray;
            try
            {
                int idx = p.DefaultOutfit.ColorId;
                if (idx >= 0 && idx < Palette.PlayerColors.Length) cor = Palette.PlayerColors[idx];
            }
            catch { }
            DesenharFeijao(new Rect(card.x + 12f, card.y + 6f, 26f, 40f), cor);

            string nome = string.IsNullOrEmpty(p.PlayerName) ? "?" : p.PlayerName;
            bool euMesmo = PlayerControl.LocalPlayer != null && p.PlayerId == PlayerControl.LocalPlayer.PlayerId;
            Nome(new Rect(card.x + 58f, card.y + 6f, card.width - 230f, 26f), nome);
            Pequeno(new Rect(card.x + 58f, card.y + 30f, card.width - 230f, 20f), euMesmo ? "você" : "jogador");

            // Nível da conta do Among Us (o jogo compartilha isso com todos na sala)
            string nivel = "Nv. ?";
            try { nivel = "Nv. " + (p.PlayerLevel + 1); } catch { }

            var pilulaNivel = new Rect(card.xMax - 160f, card.y + 14f, 70f, 28f);
            Retangulo(pilulaNivel, Dourado, 14f);
            EtiquetaEscura(pilulaNivel, nivel);

            var pilulaId = new Rect(card.xMax - 82f, card.y + 14f, 72f, 28f);
            Retangulo(pilulaId, CinzaTrilho, 14f);
            EtiquetaClara(pilulaId, "sem id");   // ID/tag do mod vêm na próxima etapa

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

        if (tex != null) MolduraDeBotao(rBotao, Dourado);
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
            if (icone != null && Imagem(icone, Caber(icone, new Rect(card.x + 10f, card.y + 9f, 80f, 80f))))
                xTexto = card.x + 102f;

            float larguraTexto = card.xMax - xTexto - 84f;
            Nome(new Rect(xTexto, card.y + 8f, larguraTexto, 28f), mod.Nome);

            string desc = disponivel ? mod.Descricao : "DLL deste mod não foi encontrada na pasta plugins.";
            Descricao(new Rect(xTexto, card.y + 36f, larguraTexto, 44f), desc);
            Pequeno(new Rect(xTexto, card.y + 76f, larguraTexto, 18f), "por " + mod.Autor);

            bool atual = GerenciadorPrestigio.EstaLigado(mod);
            var rInterruptor = new Rect(card.xMax - 70f, card.y + card.height / 2f - 16f, 58f, 32f);
            bool novo = Interruptor(rInterruptor, atual, disponivel);
            if (novo != atual) GerenciadorPrestigio.Mudar(mod, novo);

            y += linha;
        }

        Pequeno(new Rect(painel.x + 20f, painel.yMax - 30f, painel.width - 40f, 20f), "Os mods começam desligados. Sua escolha fica salva.");

        DesenharBotaoConfiguracoes(bx, painel.yMax + 10f, bl);
    }

    // ---------- botão Configurações + painel (host) ----------

    private static void DesenharBotaoConfiguracoes(float bx, float by, float bl)
    {
        var rBotao = new Rect(bx, by, bl, 46f);
        bool clicou = BotaoTexto(rBotao, _configAberto ? "FECHAR CONFIGURAÇÕES" : "CONFIGURAÇÕES");
        if (clicou) _configAberto = !_configAberto;

        if (!_configAberto) return;

        bool avisoLigado = AvisoSala.Ativo;
        float altura = avisoLigado ? 330f : 150f;
        var painel = new Rect(bx, by + 56f, 540f, altura);
        FundoDoPainel(painel, "Configurações", "Só você, o host, vê este menu");

        float y = painel.y + 80f;

        // --- Linha 1: avisar que a sala é modificada ---
        var linha1 = new Rect(painel.x + 14f, y, painel.width - 28f, 56f);
        Retangulo(linha1, FundoCard, 14f);
        Nome(new Rect(linha1.x + 14f, linha1.y + 8f, linha1.width - 110f, 24f), "Avisar que a sala está modificada");
        Pequeno(new Rect(linha1.x + 14f, linha1.y + 32f, linha1.width - 110f, 20f), "Manda a mensagem no chat do lobby (padrão: ativado).");
        var rInt1 = new Rect(linha1.xMax - 70f, linha1.y + linha1.height / 2f - 16f, 58f, 32f);
        bool novoAviso = Interruptor(rInt1, avisoLigado, true);
        if (novoAviso != avisoLigado) AvisoSala.Ativo = novoAviso;
        y += 66f;

        if (avisoLigado)
        {
            // --- Sub-opção 1: avisar quando alguém entrar ---
            bool entradaAtual = AvisoSala.AvisarNaEntrada;
            var linha2 = new Rect(painel.x + 34f, y, painel.width - 48f, 50f);
            Retangulo(linha2, FundoCard, 14f);
            Nome(new Rect(linha2.x + 14f, linha2.y + 6f, linha2.width - 110f, 22f), "↳ Avisar quando alguém entrar");
            Pequeno(new Rect(linha2.x + 14f, linha2.y + 28f, linha2.width - 110f, 18f), "Padrão: ativado.");
            var rInt2 = new Rect(linha2.xMax - 70f, linha2.y + linha2.height / 2f - 16f, 58f, 32f);
            bool novoEntrada = Interruptor(rInt2, entradaAtual, true);
            if (novoEntrada != entradaAtual) AvisoSala.AvisarNaEntrada = novoEntrada;
            y += 60f;

            // --- Sub-opção 2: intervalo entre avisos (10 / 15 / 20 segundos) ---
            var linha3 = new Rect(painel.x + 34f, y, painel.width - 48f, 56f);
            Retangulo(linha3, FundoCard, 14f);
            Nome(new Rect(linha3.x + 14f, linha3.y + 8f, linha3.width - 24f, 22f), "↳ Espaço entre os avisos");
            int intervaloAtual = AvisoSala.IntervaloSegundos;
            float xOpcao = linha3.x + 14f;
            foreach (int opcao in new[] { 10, 15, 20 })
            {
                var rOpcao = new Rect(xOpcao, linha3.y + 30f, 72f, 22f);
                bool selecionado = intervaloAtual == opcao;
                Retangulo(rOpcao, selecionado ? Verde : CinzaTrilho, 10f);
                EtiquetaClara(rOpcao, opcao + "s");
                if (!selecionado && Clique(rOpcao)) AvisoSala.IntervaloSegundos = opcao;
                xOpcao += 80f;
            }
            y += 70f;
        }

        // --- Linha final: texto de diagnóstico no canto da tela ---
        bool seloAtual = Posicoes.MostrarSelo.Value;
        var linha4 = new Rect(painel.x + 14f, y, painel.width - 28f, 56f);
        Retangulo(linha4, FundoCard, 14f);
        Nome(new Rect(linha4.x + 14f, linha4.y + 8f, linha4.width - 110f, 24f), "Texto de diagnóstico");
        Pequeno(new Rect(linha4.x + 14f, linha4.y + 32f, linha4.width - 110f, 20f), "Mostra o texto pequeno no canto da tela (padrão: desativado).");
        var rInt4 = new Rect(linha4.xMax - 70f, linha4.y + linha4.height / 2f - 16f, 58f, 32f);
        bool novoSelo = Interruptor(rInt4, seloAtual, true);
        if (novoSelo != seloAtual) Posicoes.MostrarSelo.Value = novoSelo;
    }
}
