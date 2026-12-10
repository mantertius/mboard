using System;
using System.Collections.Generic;
using System.IO;
using Mboard.Engine;

namespace Mboard.App;

/// <summary>Os dois idiomas, cada um com o seu dicionário e o seu aprendizado, e a sessão
/// de digitação que segue o idioma ativo.</summary>
public sealed class EngineHost
{
    private readonly Dictionary<string, LanguageModel> _models = new();

    public TypingSession Session { get; }
    public string Language { get; private set; }
    public LanguageModel Current => _models[Language];

    public EngineHost(string language)
    {
        foreach (var lang in Lexicon.EmbeddedLanguages)
            _models[lang] = new LanguageModel(Lexicon.LoadEmbedded(lang), LoadUser(lang));
        Language = _models.ContainsKey(language) ? language : "pt-BR";
        Session = new TypingSession(() => Current);
    }

    public IReadOnlyList<string> Languages => Lexicon.EmbeddedLanguages;

    public void SetLanguage(string language)
    {
        if (!_models.ContainsKey(language)) return;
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

    private static UserModel LoadUser(string lang)
    {
        try
        {
            string path = Settings.UserModelPath(lang);
            // A versão 0.1 guardava um arquivo só; ele vira o aprendizado do português.
            if (!File.Exists(path) && lang == "pt-BR" && File.Exists(Settings.LegacyUserModelPath))
                path = Settings.LegacyUserModelPath;
            if (File.Exists(path))
            {
                using var s = File.OpenRead(path);
                return UserModel.Load(s);
            }
        }
        catch (Exception) { /* começa do zero se o arquivo estiver ruim */ }
        return new UserModel();
    }

    public void SaveUser()
    {
        Directory.CreateDirectory(Settings.Folder);
        foreach (var (lang, model) in _models)
        {
            string path = Settings.UserModelPath(lang);
            string tmp = path + ".tmp";
            using (var s = File.Create(tmp)) model.User.Save(s);
            File.Move(tmp, path, overwrite: true);
        }
    }
}
