using Business.Repository;
using Core.Enums;
using Core.Helpers;
using Core.Models.Database;
using Core.Models.Dtos;
using Core.Models.Dtos.Repository;
using Core.Ports;
using DataAccess;
using static Tests.Shared.TestToken;

namespace Transport.Tests
{
    /// <summary>
    /// A TestApp's repository, worked with the calls its pages make, and real git. Its flows wait, once
    /// each: how long says which version is there. A folder stands in for the remote, which git reaches
    /// as it does a server.
    /// </summary>
    public sealed class TestRepository
    {
        private readonly TestApp _app;

        public TestRepository(TestApp app)
        {
            _app = app;
            Folder = PathHelper.GetRepositoryPath(app.DataFolder);
            RemoteFolder = Path.Combine(app.DataFolder, "remote.git");
        }

        public string Folder { get; }
        public string RemoteFolder { get; }

        /// <summary>As an address: git takes a path that is not there for an SSH one.</summary>
        public string RemoteAddress
        {
            get { return new Uri(RemoteFolder).AbsoluteUri; }
        }

        /// <summary>Makes the repository, as the app does once it has opened. Nobody on this PC signs its commits.</summary>
        public async Task StartAsync()
        {
            await _app.DoAsync("Settings.set", new SetAppSettingDto { Key = AppSettingKeyEnum.GIT_AUTHOR_NAME, Value = "Somebody" });
            await _app.DoAsync("Settings.set", new SetAppSettingDto { Key = AppSettingKeyEnum.GIT_AUTHOR_EMAIL, Value = "somebody@example.com" });

            await _app.Service<IGitRepositoryService>().StartAsync(Ct);
        }

        /// <summary>Saves a new flow, and gives its id.</summary>
        public int AddFlow(string name, int milliseconds)
        {
            FlowStep wait = new FlowStep { FlowStepType = FlowStepTypeEnum.WAIT, Name = "Wait", WaitForMilliseconds = milliseconds };

            return _app.Database.SaveFlow(new Flow { Name = name }, wait);
        }

        /// <summary>Saves a new flow that looks for these pictures, the first called template-aaaaa.png, and gives its step.</summary>
        public FlowStep AddSearch(string name, params byte[][] pictures)
        {
            Flow flow = new Flow { Name = name };
            List<FlowStepTemplate> templates = new List<FlowStepTemplate>();
            for (int i = 0; i < pictures.Length; i++)
            {
                FlowTemplate template = new FlowTemplate { Flow = flow, Name = $"template-{new string((char)('a' + i), 5)}.png", TemplateImage = pictures[i] };
                templates.Add(new FlowStepTemplate { OrderNumber = i, FlowTemplate = template });
            }
            FlowStep search = new FlowStep { FlowStepType = FlowStepTypeEnum.SEARCH_IMAGE, Name = "Find", FlowStepTemplates = templates };
            _app.Database.SaveFlow(flow, search);

            return search;
        }

        /// <summary>Changes how long a flow waits, as its step's form does.</summary>
        public async Task SetWaitAsync(int flowId, int milliseconds)
        {
            FlowStepDto form = await StepOfAsync(flowId);
            form.WaitForMilliseconds = milliseconds;
            await _app.CallAsync<FlowStepDto>("FlowStep.update", form);

            await WriteAsync(flowId);
        }

        /// <summary>How long a flow waits, as the app has it now.</summary>
        public async Task<int> WaitOfAsync(int flowId)
        {
            return (await StepOfAsync(flowId)).WaitForMilliseconds;
        }

        /// <summary>The names of the flows the app shows.</summary>
        public async Task<List<string>> FlowsAsync()
        {
            return (await _app.CallAsync<LazyResponseDto<FlowDto>>("Flow.getLazy", new LazyRequestDto())).Data.Select(x => x.Name).ToList();
        }

        /// <summary>Writes a flow's files, as the app does once its saves go quiet.</summary>
        public Task WriteAsync(int flowId)
        {
            return _app.Service<IGitRepositoryService>().WriteAsync([flowId], Ct);
        }

        /// <summary>Commits everything that changed, and gives the commit's sha.</summary>
        public async Task<string> CommitAsync(string message)
        {
            List<RepositoryFileChangeDto> changes = await _app.CallAsync<List<RepositoryFileChangeDto>>("Repository.getChanges");
            RepositoryCommitRequestDto commit = new RepositoryCommitRequestDto { Message = message, Paths = changes.Select(x => x.Path).ToList() };

            return (await _app.CallAsync<RepositoryCommitDto>("Repository.commit", commit)).Sha;
        }

        /// <summary>Gives it an empty remote, and sends the branch there.</summary>
        public async Task ShareAsync()
        {
            LibGit2Sharp.Repository.Init(RemoteFolder, isBare: true);
            _app.Service<IGitService>().SetRemoteUrl(Folder, RemoteAddress);

            await _app.CallAsync<RepositoryPushDto>("Repository.push");
        }

        /// <summary>Makes this the repository of a second PC, with what the first one has sent.</summary>
        public async Task JoinAsync(TestRepository first)
        {
            await StartAsync();
            _app.Service<IGitService>().SetRemoteUrl(Folder, first.RemoteAddress);

            RepositoryPullDto pull = await _app.CallAsync<RepositoryPullDto>("Repository.previewPull");
            await _app.CallAsync<RepositoryBranchSwitchDto>("Repository.pull", pull.RemoteSha);
        }

        private async Task<FlowStepDto> StepOfAsync(int flowId)
        {
            using AppDbContext db = _app.Database.CreateDbContext();
            int stepId = db.FlowSteps.Where(x => x.RootId == flowId).Select(x => x.Id).Single();

            return await _app.CallAsync<FlowStepDto>("FlowStep.get", stepId);
        }
    }
}
