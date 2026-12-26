# Settings

## Execution

**Screenshots kept per execution** — how many of an execution's last screenshots it keeps, so you can
see what a step was looking at before the execution ended. They are written to disk as it ends. 50
unless changed, 5 at least and 100 at most. To keep none, set Keep on the execution page to Steps
only.

## Repository

Where every flow is kept as a file, in a git repository on this computer, with **Open folder**, the
branch, the number of commits and how many flows have changes not committed yet.

Every commit is by the name and email in the computer's git configuration, or by the computer's
user name when it has none.

## AI

Every AI feature uses a model on this machine, through Ollama, and is off without it: install
Ollama from ollama.com, start it, and choose a model it has downloaded. Each feature checks first
and stays disabled rather than failing when clicked, and so does "This flow is a QA test" when
recording. The top of the panel says whether AI is on, and if not, what is in the way.

**Ollama address** — where Ollama is listening. The default is right unless you moved it.

**Model** — which of the models downloaded into Ollama to use. A model that cannot call tools or see
images is greyed out with why, since every AI feature needs both. One can be downloaded from the
list under it, which offers only models that can, from small to big: qwen3.5:4b, qwen3-vl:4b-instruct,
qwen3.5:9b, gemma4:12b, ministral-3:14b, mistral-small3.2:24b and qwen3.5:27b. Any other model in
Ollama's library that can do both works too, but not its cloud models, the ones whose name ends in
`cloud`: Ollama's own servers answer for those and not this machine, so they are never listed.

The Home page has the same choice, and says whether the model is in memory and how much it
takes. **Free memory** there tells Ollama to let the model go: a busy model finishes what it is doing
first, and the next thing that asks loads it again. Ollama lets it go by itself some minutes after
its last use, 5 by default.

**Cloud model** — `NONE` or `OPENAI`, on top of the local model and never instead of it. Once it has
a key and a model it answers in the local model's place.

**API key** — the cloud model's. Once saved it is never sent back to the page; the page is told a
key is set, not what it is.

**Model**, under the cloud model — a short curated list.

**Let the cloud model see your screen** — off by default. Text a Read Text step found could be an
account number or a password, and a screenshot is whatever was on screen. The local model always
sees it, because nothing leaves this machine.

## Text recognition

Lists the text readers: Latin, built in, and the ones that can be downloaded for a Search Text step
that reads other writing - Greek, Cyrillic, Chinese and others, a few megabytes each. A download
needs no administrator permission and is checked before it is kept.

## Hotkeys

Recording keys — pause or resume, and stop, F9 and F10 by default. They work whatever window is in
front and are never recorded, but still reach that window, so rebind any the recorded application
uses.

Debugger keys — continue, step into, step over, pause, stop. Defaults are single keys rather than
combinations.

## Discord bots

Name, webhook URL, the bot name to post as, an avatar, and a rate limit in seconds. The webhook URL
is the credential and is never logged. It comes from Discord: Edit Channel → Integrations → Create
Webhook (View Webhooks → New Webhook when the channel has some already) → Copy Webhook URL, which
needs the Manage Webhooks permission. Anyone with the URL can post to that channel.
