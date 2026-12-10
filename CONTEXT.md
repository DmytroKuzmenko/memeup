# MemeUp

MemeUp teaches German through real memes and funny moments from German films, cartoons and everyday life. AI explains the local humour behind each one and turns it into exercises.

## Language

### Content

**Meme**:
A real piece of humour from an existing source, such as an internet meme, a film or TV scene, a cartoon moment or a situation from German everyday life. MemeUp never invents memes.
_Avoid_: Post, picture, joke

**Meme Source**:
The original place a Meme comes from (a URL plus its author or work), always shown as attribution.
_Avoid_: Origin, reference

**Enhanced Copy**:
A cleaned-up, upscaled version of a Meme's original image that MemeUp stores and shows, with a link back to the Meme Source.
_Avoid_: Remaster, mirror

**Fallback Illustration**:
A neutral generated image of the situation, with the quote overlaid. It is used when the original is unusable, and it never imitates recognisable characters or a specific work's style.
_Avoid_: Recreation, AI meme

**Meme Card**:
Everything MemeUp knows about a Meme for teaching: transcript, literal translation, humour explanation, Kulturnotiz, vocabulary and slang, grammar focus and CEFR level.
_Avoid_: Analysis, meme details

**Kulturnotiz**:
A short note about the German cultural fact a Meme depends on, such as Pfand, Kehrwoche or Feierabend.
_Avoid_: Culture tip, fun fact

**Explanation Language**:
The language a Learner reads explanations in: the UI language (de, en, uk) or simple German for immersion ("Erklär's auf Deutsch").

### Course

**Theme**:
A top-level group of Memes about one area of German life, for example Deutsche Bahn, Bürokratie or Essen & Trinken.
_Avoid_: Section, category, topic

**Level**:
An ordered set of Memes within a Theme that a Learner unlocks and completes as a unit.
_Avoid_: Lesson, stage

**Task**:
One exercise built from a Meme Card. A Meme has several Tasks.
_Avoid_: Question, exercise, quiz

**Choice Task**:
A Task with a fixed correct answer that is checked without AI: Anagram, ImageChoice, TextChoice, GapFill or Matching.

**Free-Answer Task**:
A Task where the Learner writes their own answer (Caption It, Explain the Joke) and AI grades it with feedback.
_Avoid_: Open question, essay

**CEFR Level**:
The A2–C1 difficulty of a Meme, shown as a badge and usable as a filter. It is never how the course is structured.

### People

**Learner**:
Someone using MemeUp to learn German, either registered or a Guest.
_Avoid_: User, player, student

**Guest**:
A Learner without an account, with stricter AI usage limits.

**Curator**:
The person who submits Memes, reviews pipeline output and approves it for Learners.
_Avoid_: Admin, editor, moderator

**Visitor**:
Someone evaluating MemeUp as a portfolio piece, typically through the Sandbox and AI Insights.
_Avoid_: Recruiter, reviewer

### AI

**Pipeline**:
The offline process that turns a submitted Meme into an approvable Meme Card with Tasks.
_Avoid_: Generator, workflow

**Pipeline Run**:
One execution of the Pipeline for one Meme, with its steps, cost and outcome.

**Candidate**:
A Meme found automatically (e.g. on Reddit or Giphy) and scored by AI, waiting in the Review Queue.
_Avoid_: Suggestion, draft

**Review Queue**:
Where a Curator approves, edits or rejects Pipeline output and Candidates. Nothing reaches Learners without approval.

**Takedown Request**:
A "Melden / Entfernen" report against a Meme. The Meme is hidden immediately until a Curator decides.
_Avoid_: Complaint, flag

**Tutor**:
The "Warum ist das lustig?" chat where a Learner asks questions about one Meme.
_Avoid_: Chatbot, assistant

**Canned Answer**:
A Tutor answer the Pipeline generates ahead of time for a common question about a Meme.
_Avoid_: FAQ, preset

**Golden Set**:
A curated set of Memes with reviewed expected output, used to evaluate prompts and models.
_Avoid_: Test data, fixtures

**Eval Run**:
One scoring of a prompt and model combination against the Golden Set, with quality, cost and latency.

**Prompt Version**:
An identified, committed revision of one prompt. Every AI call records the Prompt Version it used.

**Sandbox**:
The public "Analyze a meme" page where a Visitor submits a URL and watches a Pipeline Run live.

**AI Insights**:
The public page showing AI cost, latency, cache hits, Eval Run scores and models in use.
