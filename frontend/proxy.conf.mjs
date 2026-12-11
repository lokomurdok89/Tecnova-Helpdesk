const target = new URL(process.env.HELPDESK_API_ORIGIN ?? 'http://127.0.0.1:5080');

if (!['http:', 'https:'].includes(target.protocol) || target.href !== `${target.origin}/`) {
  throw new Error('HELPDESK_API_ORIGIN must be an HTTP(S) origin, without credentials or a path.');
}

export default {
  '/api/**': { target: target.origin, changeOrigin: true },
};
