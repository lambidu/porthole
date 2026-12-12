// The Display has no one to press a button. Blazor's own reconnection can miss a server restart behind adb reverse,
// where the device's socket may stay open with nothing at the other end, so the page also asks the server which run
// it is. It reloads when the run has changed, or when the server answers again after going quiet.
const boot = document.querySelector('meta[name="porthole-boot"]').content;
let lost = false;

const check = async () => {
	const abort = new AbortController();
	const timer = setTimeout(() => {
		abort.abort();
	}, 4000);
	try {
		const response = await fetch('boot', { cache: 'no-store', signal: abort.signal });
		if (response.ok && ((await response.text()) !== boot || lost)) {
			location.reload();
			return;
		}
		lost = !response.ok;
	} catch (ex) {
		lost = true;
		console.error('[display] server not reachable', ex);
	} finally {
		clearTimeout(timer);
	}
	setTimeout(check, 5000);
};

setTimeout(check, 5000);

document.getElementById('components-reconnect-modal').addEventListener('components-reconnect-state-changed', (event) => {
	if (event.detail.state === 'rejected') {
		location.reload();
	}
});
