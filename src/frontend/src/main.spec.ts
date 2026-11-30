const bootstrap = vi.hoisted(() => vi.fn());
vi.mock('@angular/platform-browser', async importOriginal => ({
  ...await importOriginal<typeof import('@angular/platform-browser')>(), bootstrapApplication: bootstrap,
}));

describe('release entry point', () => {
  beforeEach(() => { vi.resetModules(); bootstrap.mockReset(); });
  afterEach(() => { vi.restoreAllMocks(); window.history.replaceState(null, '', '/'); });

  it('scrubs before bootstrap can execute any initializer or client factory', async () => {
    window.history.replaceState(null, '', '/?code=synthetic-private-code#access_token=synthetic&type=recovery');
    bootstrap.mockImplementation(() => {
      expect(window.location.pathname + window.location.search + window.location.hash).toBe('/login');
      return Promise.resolve();
    });
    await import('./main');
    expect(bootstrap).toHaveBeenCalledOnce();
  });

  it('does not bootstrap at all when cleanup fails', async () => {
    window.history.replaceState(null, '', '/reset-password?code=synthetic-private-code');
    vi.spyOn(window.history, 'replaceState').mockImplementation(() => { throw new Error(window.location.href); });
    await expect(import('./main')).rejects.toThrow('Unable to safely discard the authentication callback.');
    expect(bootstrap).not.toHaveBeenCalled();
  });

  it('does not log raw bootstrap errors', async () => {
    const log = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    bootstrap.mockRejectedValue(new Error('synthetic-private-URL-content'));
    await import('./main');
    expect(log).toHaveBeenCalledExactlyOnceWith('Unable to start Game Library.');
  });
});
