using Paker.Core;
using Paker.Core.Assistant;

int checks = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); checks++; }
long rev = 0; bool has = true; var time = DateTimeOffset.UtcNow;
var c = ArchiveAssistant.Create(() => rev, () => has, () => time);
foreach (var (lang, _) in L.Languages)
{
    var terms = ArchiveAssistant.Examples(lang);
    Check(terms.Count == 4 && terms.All(t => !string.IsNullOrWhiteSpace(t)), "localized labels " + lang);
    c.SetMode(AssistantMode.Advisor);
    for (int i = 0; i < terms.Count; i++)
    {
        var p = c.Prepare(terms[i], lang);
        Check(p.Plan is not null, "recognized advice " + lang + " " + terms[i]);
        var result = c.Consume(p.Plan!.Id);
        Check(result.Status == AssistantStatus.Accepted && (result.ActionId == "archive.help" || result.ActionId!.StartsWith("archive.guide.")), "read only");
    }
    c.SetMode(AssistantMode.Executor);
    var extract = c.Prepare(terms[3], lang);
    Check(extract.Status == AssistantStatus.NeedsConfirmation, "extract confirmation");
    Check(c.Consume(extract.Plan!.Id).Status == AssistantStatus.NeedsConfirmation, "cannot bypass");
    var accepted = c.Consume(extract.Plan.Id, true);
    Check(accepted.Status == AssistantStatus.Accepted && accepted.ActionId == "archive.extract", "explicitly accepted");
    Check(c.Consume(extract.Plan.Id, true).Status == AssistantStatus.Expired, "no replay");
}
c.SetMode(AssistantMode.Executor);
Check(c.Prepare("cmd.exe /c del *", "pl").Status == AssistantStatus.Unknown, "no arbitrary command");
Check(c.Prepare("rozpakuj archiwum C:\\secret.zip", "pl").Status == AssistantStatus.Unknown, "no arbitrary path");
has = false;
Check(c.Prepare("testuj archiwum", "pl").Status == AssistantStatus.Unavailable, "must have archive");
has = true;
var p1 = c.Prepare("wypakuj archiwum", "pl").Plan!;
rev++;
Check(c.Consume(p1.Id, true).Status == AssistantStatus.Expired, "changed archive invalidates");
var p2 = c.Prepare("wypakuj archiwum", "pl").Plan!;
time = time.AddSeconds(61);
Check(c.Consume(p2.Id, true).Status == AssistantStatus.Expired, "expired confirmation");
var p3 = c.Prepare("wypakuj archiwum", "pl").Plan!;
c.SetMode(AssistantMode.Guide);
Check(c.Consume(p3.Id, true).Status == AssistantStatus.Expired, "mode change invalidates");
c.SetMode(AssistantMode.Executor);
var p4 = c.Prepare("wypakuj archiwum", "pl").Plan!;
c.Cancel();
Check(c.Consume(p4.Id, true).Status == AssistantStatus.Expired, "cancel invalidates");
var p5 = c.Prepare("testuj archiwum", "pl").Plan!;
has = false;
Check(c.Consume(p5.Id).Status == AssistantStatus.Expired, "reauthorize before dispatch");
Console.WriteLine($"PASS: {checks} checks (14 locales, modes, validation, expiry, authorization, replay)");
