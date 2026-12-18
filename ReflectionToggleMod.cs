using System;
using System.Reflection;

namespace MenuMods.Core;

/// <summary>
/// Liga/desliga um mod PRONTO (só DLL) mexendo no "interruptor" estático dele.
/// Não precisa do código-fonte do mod: ele só precisa ter um bool estático
/// (ex.: Plugin.Ativado) que o próprio mod usa para decidir se funciona.
/// </summary>
public class ReflectionToggleMod : IMod
{
    private const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public string Id { get; }
    public string Nome { get; }
    public string Descricao { get; }
    public string Autor { get; }
    public string Icone => null;

    private readonly string _assembly;
    private readonly string _tipo;
    private readonly string _membro;
    private FieldInfo _campo;
    private PropertyInfo _prop;

    public ReflectionToggleMod(string id, string nome, string descricao, string autor,
                               string assembly, string tipo, string membro)
    {
        Id = id; Nome = nome; Descricao = descricao; Autor = autor;
        _assembly = assembly; _tipo = tipo; _membro = membro;
    }

    private bool Resolver()
    {
        if (_campo != null || _prop != null) return true;

        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a.GetName().Name != _assembly) continue;
            var t = a.GetType(_tipo, false);
            if (t == null) continue;
            _campo = t.GetField(_membro, Flags);
            if (_campo == null) _prop = t.GetProperty(_membro, Flags);
            if (_campo != null || _prop != null) return true;
        }
        return false;
    }

    public bool Disponivel => Resolver();

    public void Definir(bool ligado)
    {
        if (!Resolver()) return;
        try
        {
            if (_campo != null) _campo.SetValue(null, ligado);
            else _prop.SetValue(null, ligado);
        }
        catch (Exception e)
        {
            Plugin.Logger.LogError($"Erro ao mudar '{Nome}': {e.Message}");
        }
    }
}
