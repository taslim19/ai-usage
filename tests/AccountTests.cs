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

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
