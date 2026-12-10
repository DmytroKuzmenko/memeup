// Aspire injects the API address as services__api__<scheme>__0 (see src/MemeUp.AppHost/AppHost.cs).
const target =
  process.env['services__api__https__0'] ??
  process.env['services__api__http__0'] ??
  'http://localhost:5000';

export default {
  '/api': { target, secure: false, changeOrigin: true },
  '/media': { target, secure: false, changeOrigin: true },
};
