---
layout: default
title: "Samples"
nav_order: 6
has_children: true
---

# Samples

Six sample applications that show you the StoryCADLib API in action. The first three use the core API only; the last three bring in Semantic Kernel and an LLM.

| Sample | Type | What You'll Learn |
|--------|------|-------------------|
| [Story Graph Basics](story-graph-basics.md) | Core | Create, populate, link, save, and reload an outline |
| [Story Metrics](story-metrics.md) | Core | Query an outline for analytics and statistics |
| [Consistency Validation](consistency-validation.md) | Core | Detect structural issues in an outline |
| [Story Diagnostic Agent](story-diagnostic-agent.md) | Semantic Kernel | LLM-powered structural diagnosis |
| [Outliner](outliner.md) | Semantic Kernel | Reverse-engineer a StoryCAD outline from prose |
| [StoryCADCritter](storycad-critter.md) | Semantic Kernel | Per-element craft critique walk with Key Questions |

## Prerequisites

Every sample needs:

- **.NET 10.0 SDK**
- **StoryCADLib**: the four small samples reference it as a NuGet package (version pinned by `StoryCADLibVersion` in `Directory.Build.props`). Outliner and StoryCADCritter build against a clone of [StoryCAD](https://github.com/storybuilder-org/StoryCAD) beside this repo, on its `dev` branch, through a `ProjectReference`: their desktop target needs a StoryCADLib built on Uno Platform 7, and no released package is.

The Semantic Kernel samples also need:

- An **OpenAI API key** set as the `OPENAI_API_KEY` environment variable
- Internet access for OpenAI API calls

## Running a Sample

For the four small samples:

```bash
cd samples/<sample-folder>
dotnet build
dotnet run
```

Outliner and StoryCADCritter have two targets; their pages give the commands.

For the Semantic Kernel samples, set your API key first:

```bash
export OPENAI_API_KEY="your-key-here"
```

## Repository Layout

Each sample lives in its own folder under the `samples/` directory of the [StoryCADAPI](https://github.com/storybuilder-org/StoryCADAPI) repository. You'll find four files inside:

```
samples/
  SampleName/
    global.json          # SDK and Uno.Sdk versions
    SampleName.csproj    # Uno.Sdk console app targeting net10.0-windows10.0.22621
    Program.cs           # Complete sample code
    README.md            # Quick reference
```

## API Coverage

Here's which API methods each sample exercises, so you can jump straight to the one that covers what you need:

| Method | Samples |
|--------|---------|
| `CreateEmptyOutline` | All |
| `AddElement` | All |
| `UpdateElementProperties` | All |
| `AddCastMember` | All except Diagnostic Agent |
| `AddRelationship` | Story Graph Basics |
| `GetAllElements` | All |
| `GetElementsByType` | Story Graph Basics, Story Metrics, Consistency Validation |
| `GetElement` | Story Graph Basics, Diagnostic Agent, StoryCADCritter |
| `GetStoryElement` | Story Metrics, Consistency Validation |
| `WriteOutline` | Story Graph Basics |
| `OpenOutline` | Story Graph Basics |
| `SearchForReferences` | Story Metrics, Consistency Validation |
| `GetKeyQuestionElements` | StoryCADCritter |
| `GetKeyQuestions` | StoryCADCritter |
