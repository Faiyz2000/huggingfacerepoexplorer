# Hugging Face Repository Explorer

A native Windows desktop application for discovering and archiving repositories from the Hugging Face Hub.

## Project status

Initial repository scaffold. The application source and build workflow are being added in the next commit(s).

## Default archive location

`D:\\HuggingfaceArchive`

The application will organize downloads by repository type (`models`, `datasets`, and `spaces`) and then by owner/repository.

## Target platform

- Windows 10/11
- .NET 8 Desktop Runtime (or self-contained release)
- Visual Studio 2022

## Hugging Face Hub

The client uses the public Hugging Face Hub API. An optional access token can be supplied for gated or private repositories to which the token's account has access. Keep tokens private and do not commit them to this repository.
