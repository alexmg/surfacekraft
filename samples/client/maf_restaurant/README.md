# MAF Restaurant Finder — Angular Client

Standalone Angular SSR client for the MAF Restaurant Finder agent sample.

## Prerequisites

- Node.js 20+
- The .NET MAF Restaurant Finder agent running (see `../../agent/maf/restaurant_finder/`)

## Setup

```bash
npm install
```

## Development

Start the Angular dev server (proxies `/a2a` to the .NET agent on port 5000):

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
DOTNET_AGENT_URL=http://localhost:5000 npm run serve:ssr
```

The SSR Node server listens on port 4000 by default (`PORT` env var to override).

## Configuration

| Env var            | Default                 | Description                         |
|--------------------|-------------------------|-------------------------------------|
| `DOTNET_AGENT_URL` | `http://localhost:5000` | URL of the .NET MAF agent backend   |
| `PORT`             | `4000`                  | Port for the SSR Express server     |
