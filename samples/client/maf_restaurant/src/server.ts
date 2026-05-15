/*
 * Copyright 2025 Google LLC
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      https://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

import {
  AngularNodeAppEngine,
  createNodeRequestHandler,
  isMainModule,
  writeResponseToNodeResponse,
} from '@angular/ssr/node';
import express from 'express';
import {join} from 'node:path';

const browserDistFolder = join(import.meta.dirname, '../browser');
const app = express();
const angularApp = new AngularNodeAppEngine();

// URL of the .NET MAF restaurant agent backend.
const dotnetAgentUrl = process.env['DOTNET_AGENT_URL'] || 'http://localhost:5000';

app.use(
  express.static(browserDistFolder, {
    maxAge: '1y',
    index: false,
    redirect: false,
  }),
);

app.post('/a2a', (req, res) => {
  let rawBody = '';

  req.on('data', (chunk: Buffer) => {
    rawBody += chunk.toString();
  });

  req.on('end', async () => {
    let requestData: Record<string, unknown> = {};
    try {
      const parsed = JSON.parse(rawBody);
      if (typeof parsed === 'object' && parsed !== null && !Array.isArray(parsed)) {
        requestData = parsed as Record<string, unknown>;
      }
    } catch {
      // treat as plain text query
      if (rawBody.trim()) {
        requestData = {query: rawBody.trim()};
      }
    }

    if (requestData['query']) {
      console.log('[a2a-middleware] Received text query:', requestData['query']);
    } else if (requestData['event']) {
      console.log('[a2a-middleware] Received UI event:', requestData['event']);
    } else {
      console.log('[a2a-middleware] Received request:', rawBody);
    }

    try {
      const response = await fetch(`${dotnetAgentUrl}/chat`, {
        method: 'POST',
        headers: {'Content-Type': 'application/json'},
        body: JSON.stringify(requestData),
      });

      if (!response.ok) {
        const error = await response.text();
        console.error('[a2a-middleware] Agent error:', error);
        res.status(response.status).json({error});
        return;
      }

      const data = await response.json();
      console.log('[a2a-middleware] Received response with', (data as any)?.parts?.length ?? 0, 'parts');
      res.set('Cache-Control', 'no-store');
      res.json(data);
    } catch (error: any) {
      console.error('[a2a-middleware] Request failed:', error.message);
      if (!res.headersSent) {
        res.status(500).json({error: error.message});
      }
    }
  });
});

app.use((req, res, next) => {
  angularApp
    .handle(req)
    .then(response => (response ? writeResponseToNodeResponse(response, res) : next()))
    .catch(next);
});

if (isMainModule(import.meta.url) || process.env['pm_id']) {
  const port = process.env['PORT'] || 4000;
  app.listen(port, error => {
    if (error) {
      throw error;
    }

    console.log(`Node Express server listening on http://localhost:${port}`);
    console.log(`Forwarding /a2a requests to .NET agent at ${dotnetAgentUrl}/chat`);
  });
}

export const reqHandler = createNodeRequestHandler(app);

