// Direct links and static sizes remain usable without this enhancement.
for (const [tag, names] of [
  ['latest', ['AutoTyper.exe']],
  ['v0.2.2', ['AutoTyperCompact.exe']]
]) {
  fetch(`https://api.github.com/repos/santa512/AutoTyper/releases/${tag === 'latest' ? tag : `tags/${tag}`}`, {
    headers: { Accept: 'application/vnd.github+json' }
  }).then(response => response.ok ? response.json() : null).then(release => {
    if (tag === 'latest' && /^v\d+\.\d+\.\d+$/.test(release?.tag_name ?? '')) {
      const version = release.tag_name.slice(1);
      document.title = `Auto Typer — Download v${version} for Windows`;
      for (const label of document.querySelectorAll('[data-release-version]')) {
        const format = label.getAttribute('data-release-version');
        label.textContent = format === 'badge' ? `VERSION ${version}`
          : format === 'short' ? `v${version}` : `Auto Typer ${version}`;
      }
    }
    for (const name of names) {
      const asset = release?.assets?.find(asset => asset.name === name);
      if (!(asset?.size > 0)) continue;
      const small = asset.size < 1000000;
      for (const label of document.querySelectorAll(`[data-download-size="${name}"]`)) {
        label.textContent = `${(asset.size / (small ? 1000 : 1000000)).toFixed(1)} ${small ? 'KB' : 'MB'}`;
      }
    }
  }).catch(() => { /* Preserve the static size if this release cannot be fetched. */ });
}
