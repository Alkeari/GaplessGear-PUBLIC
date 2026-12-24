using System;
using System.Net.Http;
using System.Threading.Tasks;
using GaplessGear.Helpers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace GaplessGear.Services
{
    public sealed class UpdateNoticeService
    {
        private const string UpdateUrl = "https://alkeari.com/updates/gapless-gear.json";

        private readonly Version _current;
        private volatile Version? _newer;
        private volatile string? _failure;
        private bool _started;
        private bool _shown;

        public UpdateNoticeService(Version current)
        {
            _current = UpdateCheck.Normalize(current);
        }

        // One request per game start, off the main thread; any failure leaves the player with no notice and nothing else.
        public void Start()
        {
            if (_started)
            {
                return;
            }
            _started = true;
            Task.Run(async () =>
            {
                try
                {
                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
                    _newer = UpdateCheck.NewerVersion(_current, await client.GetStringAsync(UpdateUrl).ConfigureAwait(false));
                }
                catch (Exception ex)
                {
                    _newer = null;
                    _failure = ex.GetType().Name + ": " + ex.Message;
                }
            });
        }

        // Called from the main thread, where the game's message log may be written.
        public void ShowIfReady()
        {
            var failure = _failure;
            if (failure != null)
            {
                _failure = null;
                GearLog.Info("Update check failed: " + failure);
            }
            var newer = _newer;
            if (_shown || newer == null)
            {
                return;
            }
            _shown = true;
            var text = new TextObject("{=GPG_update_notice}Gapless Gear {NEWER} is out. You are running {CURRENT}.");
            text.SetTextVariable("NEWER", newer.ToString(3));
            text.SetTextVariable("CURRENT", _current.ToString(3));
            InformationManager.DisplayMessage(new InformationMessage(text.ToString()));
        }
    }
}
