using System.Text.Json;
using Business.Recording.Setup;
using Core.Enums;
using Core.Models.Business;
using Core.Models.Dtos;
using Tests.Shared.Fakes;
using static Tests.Shared.TestToken;

namespace Business.Tests.Recording.Generation
{
    /// <summary>
    /// A recording, reviewed: one click on the email field of a site in Chrome, and the address
    /// typed into it. With the flow it goes into, and what a model says when it is asked for words.
    /// </summary>
    internal sealed class InvoicesRecording
    {
        public const string PAGE = "The sign-in page of the invoices site.";

        private const int CHROME = 9;
        private const string PROPOSE_TEST = "You help turn a recording into a QA test";

        private readonly TestServices _services;

        public InvoicesRecording(TestServices services)
        {
            _services = services;
            services.Windows.With(new WindowHandle(7), "chrome", processId: CHROME);
            services.Processes.Launchers[CHROME] = @"C:\Program Files\Google\Chrome\Application\chrome.exe";

            Recorded.Actions.Add(new RecordedActionDto { Index = 0, Kind = RecordedActionKindEnum.CLICK, LocationX = 400, LocationY = 300, ScreenshotIndex = 0, WaitedMilliseconds = 1200, Window = RecordedWindowEnum.MAIN_AREA });
            Recorded.Actions.Add(new RecordedActionDto { Index = 1, Kind = RecordedActionKindEnum.TYPING, Text = "ops@example.com" });
            Recorded.ClickedElements.Add(new ClickedElementDto { ActionIndex = 0, X = 380, Y = 290, Width = 40, Height = 20, Text = "Email", FoundBy = ElementFoundByEnum.MODEL, Image = [2] });

            Reviewed.Actions.Add(new ReviewedActionDto { ActionIndex = 0, Choice = ReviewChoiceEnum.WAIT_AND_CLICK });
            Reviewed.Actions.Add(new ReviewedActionDto { ActionIndex = 1, Choice = ReviewChoiceEnum.INPUT, InputName = "email" });
        }

        public RecordingResultDto Recorded { get; } = new RecordingResultDto();
        public ReviewedRecordingDto Reviewed { get; } = new ReviewedRecordingDto();

        /// <summary>What the model was asked, but for its looks at the screen.</summary>
        public List<OllamaChat> Asked
        {
            get
            {
                lock (_services.Ollama.Chats)
                    return _services.Ollama.Chats.Where(x => !IsLook(x)).ToList();
            }
        }

        /// <summary>What the model was asked of a screenshot.</summary>
        public List<OllamaChat> Looks
        {
            get
            {
                lock (_services.Ollama.Chats)
                    return _services.Ollama.Chats.Where(IsLook).ToList();
            }
        }


        // ================================================================
        // Public methods
        // ================================================================

        /// <summary>The flow as the Record page makes it before the first click.</summary>
        public async Task<int> NewFlowAsync(bool isQaTest = false)
        {
            RecordingSetupDto setup = new RecordingSetupDto
            {
                Name = "Download invoices",
                Description = "Logs in and downloads last month's invoices.",
                IsQaTest = isQaTest,
                ProcessName = "chrome",
                ScalesWith = ScalesWithEnum.DPI,
                AddsLaunchStep = true,
            };

            ResultDto<int> created = await _services.Service<IRecordingSetupService>().CreateFlowAsync(setup, Ct);
            created.IsSuccess.ShouldBeTrue(created.ErrorMessage);

            return created.Data;
        }

        public static RecordingScreenDto ScreenAt(int actionIndex)
        {
            return new RecordingScreenDto { ActionIndex = 0, Image = [1], X = 0, Y = 0, Width = 800, Height = 600, Dpi = 96 };
        }

        /// <summary>
        /// The model's words for the draft's searches, and for a QA test its stages and checks.
        /// Text is said as it is.
        /// </summary>
        public void ModelSays(object names, object? test = null)
        {
            _services.Ollama.Says(chat =>
            {
                if (IsLook(chat))
                    return PAGE;

                object answer = names;
                if (chat.Instructions.StartsWith(PROPOSE_TEST, StringComparison.Ordinal))
                    answer = test ?? new { stages = Array.Empty<object>(), checks = Array.Empty<object>() };

                return answer as string ?? JsonSerializer.Serialize(answer);
            });
        }

        /// <summary>The script it was sent, changed, as its answer to a revision.</summary>
        public void ModelRevises(Func<string, string> change)
        {
            const string SCRIPT = "The script:";

            _services.Ollama.Says(chat =>
            {
                string request = chat.Messages[0].Text;
                string script = request[(request.IndexOf(SCRIPT, StringComparison.Ordinal) + SCRIPT.Length)..].Trim();

                return JsonSerializer.Serialize(new { script = change(script), notes = new[] { "Check the email field." }, inputRenames = Array.Empty<object>() });
            });
        }

        /// <summary>The words for the one search the recording has.</summary>
        public static object Named(string name, string comment = "", string notFound = "", string[]? notes = null, string[]? questions = null)
        {
            return new
            {
                steps = new[] { new { id = "S1", name, comment, notFound } },
                questions = questions ?? [],
                notes = notes ?? [],
            };
        }


        // ================================================================
        // Private methods
        // ================================================================

        private static bool IsLook(OllamaChat chat)
        {
            return chat.Messages.Any(x => x.Images.Count > 0);
        }
    }
}
