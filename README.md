# Hugging Face Repository Explorer

A standalone Windows desktop application for discovering, inspecting, and archiving repositories from the Hugging Face Hub. It is a new C#/.NET application with its own solution, project, namespace, Hub API client, interface, and build pipeline.

## Features

- Search Hub models, datasets, and Spaces.
- Display repository IDs, download counts, likes, and task tags.
- Inspect the repository file tree and file sizes.
- Download all files from the selected repository while preserving subdirectories.
- Stream file content directly to disk, suitable for large model weights.
- Optional Hugging Face access token for gated/private repositories to which the token has been granted access.
- Validate local destination paths before writing downloaded files.

## Default archive directory

The application defaults to:

    D:\HuggingfaceArchive

Repository content is separated by type and owner/repository ID:

    D:\HuggingfaceArchive\models\owner\repository
    D:\HuggingfaceArchive\datasets\owner\repository
    D:\HuggingfaceArchive\spaces\owner\repository

Use the Browse button to select another destination.

## Requirements

- Windows 10 or Windows 11, x64
- .NET 8 SDK to build
- Visual Studio 2022 with the .NET desktop development workload (optional if using the CLI)

## Build

Open HuggingFaceRepositoryExplorer.sln in Visual Studio 2022 and build the Release configuration.

Alternatively, from a Developer PowerShell or terminal:

    dotnet restore HuggingFaceRepositoryExplorer.sln
    dotnet build HuggingFaceRepositoryExplorer.sln --configuration Release

## Run

    dotnet run --project src/HuggingFaceRepositoryExplorer/HuggingFaceRepositoryExplorer.csproj

## Download behavior

The current version archives the selected repository's main revision. It reads the Hub repository tree, then downloads each file using the Hugging Face resolve endpoint. Git LFS-backed weights are retrieved through the same Hub file endpoint. The application does not clone Git history, branches, issues, or pull requests.

Large repositories can occupy hundreds of gigabytes. Confirm available disk space before starting a download. A download interrupted by network failure may leave partially downloaded files; run the download again to replace them.

## Authentication and gated repositories

Public repositories generally do not require a token. For gated or private repositories, enter a Hugging Face User Access Token that has access to the target repository. The application keeps the token in process memory and does not save it to a configuration file.

A token does not grant access automatically. You must satisfy repository approval and license requirements. Do not share or commit your token, and use the minimum permissions necessary.

## Limitations of this initial release

- Repository revision is currently fixed to main.
- Search returns up to 100 matches per request.
- Downloads are sequential; parallel download and resume support are not included yet.
- The app does not persist search history or credentials.
- Repository license terms remain the user's responsibility.

## Source layout

    src/HuggingFaceRepositoryExplorer/
      Models/HubRepository.cs
      Services/HuggingFaceHubClient.cs
      MainForm.cs
      Program.cs
      HuggingFaceRepositoryExplorer.csproj

## License

No open-source license has been assigned yet. All rights reserved unless the repository owner adds a license file.