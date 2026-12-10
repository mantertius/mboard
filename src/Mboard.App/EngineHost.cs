using System;
using System.Collections.Generic;
using System.IO;
using Mboard.Engine;

namespace Mboard.App;

/// <summary>Dicionários, reconhecimento e sugestões dos dois idiomas, com a troca de
/// idioma valendo na hora para a sessão de digitação.</summary>
public sealed class EngineHost
{
    private readonly Dictionary<string, (SwipeDecoder Decoder, Suggester Suggester)> _langs = new();

    public UserModel User { get; }
    public TypingSession Session { get; }
    public string Language { get; private set; }

    public EngineHost(string language)
    {
        User = LoadUser();
        foreach (var lang in Lexicon.EmbeddedLanguages)
        {
            var lex = Lexicon.LoadEmbedded(lang);
            _langs[lang] = (new SwipeDecoder(lex, KeyboardLayout.Qwerty), new Suggester(lex, KeyboardLayout.Qwerty, User));
        }
        Language = _langs.ContainsKey(language) ? language : "pt-BR";
        Session = new TypingSession(() => _langs[Language].Decoder, () => _langs[Language].Suggester, User);
    }

    public IReadOnlyList<string> Languages => Lexicon.EmbeddedLanguages;

    public void SetLanguage(string language)
    {
        if (!_langs.ContainsKey(language)) return;
        Language = language;
        Session.Reset();
    }

    public string NextLanguage()
    {
        var list = Lexicon.EmbeddedLanguages;
        int i = 0;
        for (int k = 0; k < list.Count; k++) if (list[k] == Language) i = k;
        return list[(i + 1) % list.Count];
    }

    private static UserModel LoadUser()
    {
        try
        {
            if (File.Exists(Settings.UserModelPath))
            {
                using var s = File.OpenRead(Settings.UserModelPath);
                return UserModel.Load(s);
            }
        }
        catch (Exception) { /* começa do zero se o arquivo estiver ruim */ }
        return new UserModel();
    }

    public void SaveUser()
    {
        Directory.CreateDirectory(Settings.Folder);
        string tmp = Settings.UserModelPath + ".tmp";
        using (var s = File.Create(tmp)) User.Save(s);
        File.Move(tmp, Settings.UserModelPath, overwrite: true);
    }
}
