# Hugging Face Repository Explorer

A Windows desktop application for discovering Hugging Face Hub repositories and maintaining a local archive catalogue.

Current application version: **1.0.7**.

## Main workspace

The main window uses nested split containers: the header can be resized vertically against the main workspace, and the Hugging Face search pane can be resized horizontally against the local archive pane. Each section has a visible border and draggable splitter. The application version is displayed in the top-right corner of the header.

Double-click a row in either repository grid to open its repository metadata in a separate window. Hub rows retrieve current metadata from the Hugging Face Hub API. Local archive rows open `repo-info.json` when present; if it is absent, the application retrieves the metadata from Hugging Face, saves it as `repo-info.json` inside that repository's local folder, and then displays it. Search accepts both the Search Hub button and Enter in the search field. Both grids support sorting by clicking column headers.

The Local Archive pane scans the actual archive directory on disk (`models`, `datasets`, and `spaces`) and does not populate itself with remote search results. It discovers owner/repository folders even when they were copied into the archive outside this application. Its index supplies metadata such as stars and archived state where available.

## Main views

- **Hugging Face Search** — search Models, Datasets, and Spaces; view repository/owner, downloads, stars, task, and last-updated metadata; multi-select repositories and download the selected set sequentially. The highlighted repository URL is displayed in the shared link field.
- **Local Archive** — catalogue tracked repositories in a grid with No., repository/owner, Repo Info (Available/Missing), detected programming language, stars, Status (Downloaded/Missing/Archived), and Last Updated.
- Search toolbar actions include Download selected (enabled only while the online grid is active and has selected rows), Download repo info (writes `repo-info.json` beside the repository archive), View repo info (opens formatted JSON), and Font + / Font − controls for both grids. The online and local grids support multi-row selection but are mutually exclusive: activating one clears selection in the other. The download button is disabled while the local grid is active.
- Enter a Hugging Face repository URL or `owner/repository` ID in the search box. Search Hub resolves it directly; Download repository also resolves and highlights the matching repository row before starting the download.
- Repositories found in Hub searches are recorded in the local index. They remain Missing until repository files are downloaded; a metadata-only `repo-info.json` does not count as a completed repository download.
- Use the Local Archive toolbar to refresh the list or mark/unmark an available repository as Archived.
- Language is inferred from source-file extensions found in the local repository folder. Weight and configuration files are not interpreted as programming languages.

## Download progress and logs

The progress display refreshes every 500 milliseconds and reports the current file, file-level bytes transferred, total bytes transferred, and overall percentage. Downloads are streamed to disk.

Each download creates a log file in:

    D:\HuggingfaceArchive\Log\yyyyMMdd_HHmmss_001.log

The timestamp and sequence suffix prevent log files created in the same second from overwriting one another.

## Default archive layout

    D:\HuggingfaceArchive
      models\owner\repository
      datasets\owner\repository
      spaces\owner\repository
      Index\repositories.json
      Log\yyyyMMdd_HHmmss_001.log

The archive root can be changed with Browse.

## Requirements and build

- Windows 10/11 x64
- .NET 8 SDK
- Visual Studio 2022 with the .NET desktop development workload

Open `HuggingFaceRepositoryExplorer.sln` and build Release, or run:

    dotnet restore HuggingFaceRepositoryExplorer.sln
    dotnet build HuggingFaceRepositoryExplorer.sln --configuration Release
    dotnet run --project src/HuggingFaceRepositoryExplorer/HuggingFaceRepositoryExplorer.csproj

## Download behavior

Downloads currently use the `main` revision and run sequentially, including multi-selection batches. Each selected online repository is processed one at a time; large-repository confirmation is shown separately for each repository. The application does not clone Git history or support download resume yet. Large model repositories may require substantial disk space. A failed download can leave partial files; retrying replaces files with the same names.

## Authentication

Public repositories generally do not require a token. For gated/private repositories, provide a Hugging Face User Access Token that already has access. The token remains in process memory and is not written to the local index or logs.

## Notes

- Hub search returns up to 100 matches per request.
- Last Updated reflects the Hub's `lastModified` metadata at the time the repository was searched.
- The local catalogue is stored separately from downloaded repository content.
- Repository license and access terms remain the user's responsibility.
