using System;
using System.Reflection;

namespace MenuMods.Core;

/// <summary>
/// Liga/desliga um mod pronto chamando o mesmo método que o comando de chat dele usa
/// (ex.: TudoMeta.Toggle("on")). Assim o mod faz toda a arrumação que faria pelo chat.
/// </summary>
public class ToggleViaMetodoMod : IMod
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public string Id { get; }
    public string Nome { get; }
    public string Descricao { get; }
    public string Autor { get; }
    public string Icone { get; }

    private readonly string _assembly;
    private readonly string _tipo;
    private readonly string _metodo;
    private MethodInfo _info;

    public ToggleViaMetodoMod(string id, string nome, string descricao, string autor, string icone,
                              string assembly, string tipo, string metodo)
    {
        Id = id; Nome = nome; Descricao = descricao; Autor = autor; Icone = icone;
        _assembly = assembly; _tipo = tipo; _metodo = metodo;
    }

    private bool Resolver()
    {
        if (_info != null) return true;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a.GetName().Name != _assembly) continue;
            var t = a.GetType(_tipo, false);
            if (t == null) continue;
            _info = t.GetMethod(_metodo, Flags, null, new[] { typeof(string) }, null);
            if (_info != null) return true;
        }
        return false;
    }

    public bool Disponivel => Resolver();

    public void Definir(bool ligado)
    {
        if (!Resolver()) return;
        try
        {
            _info.Invoke(null, new object[] { ligado ? "on" : "off" });
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError("Erro ao mudar '" + Nome + "': " + e.Message);
        }
    }
}
