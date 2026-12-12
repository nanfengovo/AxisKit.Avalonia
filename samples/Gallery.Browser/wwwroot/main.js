const loading = document.getElementById('loading');
try {
    const { dotnet } = await import('./_framework/dotnet.js');
    const runtime = await dotnet.create();
    const exitCode = await runtime.runMain(runtime.getConfig().mainAssemblyName, []);
    if (exitCode) throw new Error('Startup failed (' + exitCode + ')');
    loading.remove();
} catch (error) {
    console.error(error);
    loading.querySelector('span').textContent = '展厅加载失败。请检查网络及浏览器的 WebAssembly 支持，然后刷新页面。';
}
