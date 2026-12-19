# OTOLEAD — LeadDiscovery

OTOLEAD helps teams across industries find potential customers and assess how closely each one matches a campaign’s ideal customer profile (ICP).

## Project status

The first sprint focuses on a testable workflow. Create a product and campaign, review a suggested ICP, approve it, research candidates, filter the results and inspect the score and explanation for each candidate. The backend calculates the scores. The demo uses mock data and simulated providers.

## Architecture

- .NET 10 LTS, ASP.NET Core MVC and Razor
- A modular monolith with Web, Application and Domain layers
- Entity Framework Core and PostgreSQL
- Interchangeable adapters for language models and data sources

The team coordinates parallel work through shared contracts, GitHub Issues, separate branches, pull requests and progress reports. The [project brief](docs/project-brief/) defines the requirements. See the [design reference](docs/design/referans_gorsel.png) for the intended interface.

## Data use

Use authorized APIs and data sources for live integrations. Keep secrets out of the repository. The project excludes unauthorized scraping, bypassing access controls and unsolicited bulk messaging.
