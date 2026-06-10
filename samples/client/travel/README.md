# A2Travel Concierge — Angular Client

Standalone Angular SSR client for the Travel Concierge agent sample.

## Prerequisites

- Node.js 20+
- The .NET Travel Concierge agent running (see `../../agent/travel_agent/`)

## Setup

```bash
npm install
```

## Development

Start the Angular dev server (proxies `/a2a` to the .NET agent on port 5001):

```bash
ng serve
```

Open [http://localhost:4200](http://localhost:4200).

## Production build

```bash
ng build
```

## Run SSR server

```bash
npm run build
DOTNET_AGENT_URL=http://localhost:5001 npm run serve:ssr
```

The SSR Node server listens on port 4001 by default (`PORT` env var to override).

## Configuration

| Env var            | Default                 | Description                         |
|--------------------|-------------------------|-------------------------------------|
| `DOTNET_AGENT_URL` | `http://localhost:5001` | URL of the .NET travel agent backend|
| `PORT`             | `4001`                  | Port for the SSR Express server     |
