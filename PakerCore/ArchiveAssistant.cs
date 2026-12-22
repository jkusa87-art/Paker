namespace Paker.Core.Assistant;

public static class ArchiveAssistant
{
    private static readonly Dictionary<string, string[]> Commands = new(StringComparer.Ordinal)
    {
        ["pl"] = new[] { "Otwórz archiwum", "Testuj archiwum", "Wypakuj do…" },
        ["fr"] = new[] { "Ouvrir une archive", "Tester l'archive", "Extraire vers…" },
        ["uk"] = new[] { "Відкрити архів", "Перевірити архів", "Розпакувати в…" },
        ["nl"] = new[] { "Archief openen", "Archief testen", "Uitpakken naar…" },
        ["de"] = new[] { "Archiv öffnen", "Archiv testen", "Entpacken nach…" },
        ["en"] = new[] { "Open archive", "Test archive", "Extract to…" },
        ["tr"] = new[] { "Arşiv aç", "Arşivi test et", "Şuraya çıkar…" },
        ["zh"] = new[] { "打开压缩包", "测试压缩包", "解压到…" },
        ["pt"] = new[] { "Abrir arquivo compactado", "Testar arquivo", "Extrair para…" },
        ["it"] = new[] { "Apri archivio", "Verifica archivio", "Estrai in…" },
        ["es"] = new[] { "Abrir archivo comprimido", "Probar archivo", "Extraer en…" },
        ["cs"] = new[] { "Otevřít archiv", "Otestovat archiv", "Rozbalit do…" },
        ["ru"] = new[] { "Открыть архив", "Проверить архив", "Извлечь в…" },
        ["sk"] = new[] { "Otvoriť archív", "Otestovať archív", "Rozbaliť do…" },
    };
    public static IReadOnlyList<string> Examples(string locale) => new[] { AssistantWords.For(locale).Help }.Concat(Commands[Commands.ContainsKey(locale) ? locale : "en"]).ToArray();

    public static AssistantController Create(Func<long> revision, Func<bool> hasArchive, Func<DateTimeOffset>? now = null)
    {
        IReadOnlyDictionary<string, IReadOnlyList<string>> Aliases(int i) => Commands.ToDictionary(p => p.Key, p =>
        {
            var a = new List<string> { i < 0 ? AssistantWords.For(p.Key).Help : p.Value[i] };
            if (p.Key == "pl" && i == 1) a.Add("sprawdź archiwum");
            if (p.Key == "pl" && i == 2) a.AddRange(new[] { "wypakuj archiwum", "rozpakuj archiwum" });
            if (p.Key == "en" && i == 2) a.Add("extract archive");
            return (IReadOnlyList<string>)a;
        }, StringComparer.Ordinal);
        HashSet<AssistantMode> advice = new() { AssistantMode.Advisor, AssistantMode.Guide };
        HashSet<AssistantMode> exec = new() { AssistantMode.Executor };
        var caps = new List<AssistantCapability> {
            new("archive.help", AssistantRisk.Read, Enum.GetValues<AssistantMode>().ToHashSet(), Aliases(-1))
        };
        var actions = new[] { "open", "test", "extract" };
        for (int i = 0; i < actions.Length; i++)
        {
            caps.Add(new("archive.guide." + actions[i], AssistantRisk.Read, advice, Aliases(i)));
            caps.Add(new("archive." + actions[i], i == 2 ? AssistantRisk.Consequential : i == 0 ? AssistantRisk.Reversible : AssistantRisk.Read, exec, Aliases(i)));
        }
        return new(caps, revision, id => id is not ("archive.test" or "archive.extract") || hasArchive(), now);
    }
}
