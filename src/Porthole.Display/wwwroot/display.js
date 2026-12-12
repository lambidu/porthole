// The Display has no one to press a button: when the server restarts or the connection drops, it keeps retrying
// and reloads itself once the server answers again.
const modal = document.getElementById('components-reconnect-modal');

const reloadWhenBack = async () => {
	try {
		const response = await fetch(location.href, { method: 'HEAD', cache: 'no-store' });
		if (response.ok) {
			location.reload();
			return;
		}
	} catch (ex) {
		console.error('[display] server not back yet', ex);
	}
	setTimeout(reloadWhenBack, 2000);
};

modal.addEventListener('components-reconnect-state-changed', (event) => {
	if (event.detail.state === 'rejected') {
		location.reload();
	} else if (event.detail.state === 'failed') {
		reloadWhenBack();
	}
});
