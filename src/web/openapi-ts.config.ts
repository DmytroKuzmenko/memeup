import { defineConfig } from '@hey-api/openapi-ts';

// Types only: the API document is the contract; HTTP calls go through Angular's HttpClient.
export default defineConfig({
  input: '../MemeUp.Api/openapi.json',
  output: { path: 'src/app/core/api/generated', format: 'prettier' },
  plugins: ['@hey-api/typescript'],
});
