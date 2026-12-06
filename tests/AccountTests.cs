using System;
using System.IO;

namespace AIMeter
{
    /// <summary>Two Codex accounts: one card per signed-in CODEX_HOME folder, told apart by id, name and account label.</summary>
    internal static class AccountTests
    {
        internal static void Register(Action<string, Action> test)
        {
            test("Each signed-in Codex home becomes its own card", TwoHomes);
            test("An account id maps back to its service", ServiceOfAccount);
            test("An account card keeps its service's logo and letters", AccountBranding);
            test("A typed account name becomes its own Codex folder", NameToFolder);
            test("A name the folder scan would reject is refused first", NameValidation);
            test("The suggested name is the first one free", NameSuggestion);
            test("Only a folder holding a Claude sign-in becomes a Claude card", ClaudeHome);
            test("A Claude account card keeps the Claude logo and letter", ClaudeBranding);
        }

        /// <summary>The name typed in the sign-in window is the folder suffix of the card it creates.</summary>
        private static void NameToFolder()
        {
            string home = Path.Combine(Settings.TestFolder, "profile-typed");
            Assert(CodexProvider.AccountHome(home, " Work ") == Path.Combine(home, ".codex-work"),
                "A typed name did not map to its codex folder.");
            Assert(CodexProvider.AccountHome(home, "WORK") == Path.Combine(home, ".codex-work"),
                "The same name in other case mapped to a second folder where the scan would read one account.");
        }

        private static void NameValidation()
        {
            Assert(CodexProvider.ValidAccountName("work") && CodexProvider.ValidAccountName("work-2") && CodexProvider.ValidAccountName("a_b"),
                "A usable account name was refused.");
            Assert(!CodexProvider.ValidAccountName("") && !CodexProvider.ValidAccountName(null)
                   && !CodexProvider.ValidAccountName("work two") && !CodexProvider.ValidAccountName("work/2")
                   && !CodexProvider.ValidAccountName("-work"),
                "An unusable account name was accepted.");
            Assert(!CodexProvider.ValidAccountName(new string('a', 25)), "A name too long for a card was accepted.");
        }

        private static void NameSuggestion()
        {
            string home = Path.Combine(Settings.TestFolder, "profile-suggest");
            Assert(CodexProvider.SuggestAccountName(home) == "work", "The first account was not offered the plain name.");
            Directory.CreateDirectory(Path.Combine(home, ".codex-work"));
            Assert(CodexProvider.SuggestAccountName(home) == "work2", "A taken name was offered again.");
            Directory.CreateDirectory(Path.Combine(home, ".codex-work2"));
            Assert(CodexProvider.SuggestAccountName(home) == "work3", "The third account was not offered the next free name.");
        }

        private static void TwoHomes()
        {
            string home = Path.Combine(Settings.TestFolder, "profile");
            Directory.CreateDirectory(Path.Combine(home, ".codex"));
            Directory.CreateDirectory(Path.Combine(home, ".codex-work"));
            File.WriteAllText(Path.Combine(home, ".codex-work", "auth.json"), "{}");
            Directory.CreateDirectory(Path.Combine(home, ".codex-empty"));   // Never signed in: no card.

            var accounts = CodexProvider.Accounts(home);
            Assert(accounts.Count == 2, "Expected the default home and one signed-in second home, got " + accounts.Count + ".");
            Assert(accounts[0].Id == "openai" && accounts[0].Primary, "The default home is not the first card.");
            Assert(accounts[1].Id == "openai-work" && accounts[1].Account == "work" && accounts[1].Name == "ChatGPT · work",
                "The second home's card is not named after its folder.");
            Assert(accounts[1].Home.EndsWith(".codex-work", StringComparison.OrdinalIgnoreCase), "The second card does not read its own home.");
        }

        private static void ServiceOfAccount()
        {
            Assert(ProviderState.ServiceOf("openai-work") == "openai" && ProviderState.AccountOf("openai-work") == "work",
                "A Codex account id was not read back as an account of ChatGPT.");
            Assert(ProviderState.ServiceOf("openai") == "openai" && ProviderState.AccountOf("openai") == null,
                "The first account is not a plain service id.");
            Assert(ProviderState.ServiceOf("cloudflare-workers-ai") == "cloudflare-workers-ai",
                "A definition id containing a dash was split as if it were an account.");
            Assert(ProviderState.IdFor("openai", "work") == "openai-work" && ProviderState.IdFor("openai", null) == "openai",
                "The card id of an account is not the service id plus its account.");
        }

        private static void AccountBranding()
        {
            Assert(Ui.MonogramText("openai-work") == "G", "The second account's card fell back to its id's initial instead of ChatGPT's.");
            Assert(Ui.BrandBrush("openai-work") == "OpenAI", "The second account's card lost the OpenAI brand colour.");
        }

        private static void ClaudeHome()
        {
            string home = Path.Combine(Settings.TestFolder, "profile-claude");
            Directory.CreateDirectory(Path.Combine(home, ".claude-work"));
            File.WriteAllText(Path.Combine(home, ".claude-work", ".credentials.json"), "{}");
            Directory.CreateDirectory(Path.Combine(home, ".claude-untouched"));
            var names = ClaudeProvider.Accounts(home);
            Assert(names.Count == 1 && names[0] == "work",
                "A folder without a sign-in, or the wrong count, became a Claude account.");
            Assert(ClaudeProvider.Accounts(Path.Combine(home, "missing")).Count == 0,
                "A profile that does not exist reported a Claude account.");
            Assert(AIMeter.Accounts.Suggest(home, ".claude-") != "work",
                "The suggested folder was one that already exists.");
        }

        private static void ClaudeBranding()
        {
            string id = ProviderState.IdFor("claude", "work");
            Assert(id == "claude-work" && ProviderState.ServiceOf(id) == "claude" && ProviderState.AccountOf(id) == "work",
                "A Claude account id was not read back as an account of Claude.");
            Assert(Ui.MonogramText(id) == "C" && Ui.BrandBrush(id) == "Claude",
                "A second Claude card fell back to its id instead of Claude's logo and colour.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
