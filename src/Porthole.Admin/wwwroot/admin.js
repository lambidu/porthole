// Moving or resizing a placement follows the pointer cell by cell in the browser, and only the dropped cells go to
// the server, so a drag never waits on a round trip.
export function arrange(grid, page) {
	grid.addEventListener('pointerdown', (start) => {
		const frame = start.target.closest('.admin-frame');
		if (!frame) {
			return;
		}
		start.preventDefault();
		const resizing = start.target.classList.contains('admin-resize');
		const columns = Number(grid.dataset.columns);
		const rows = Number(grid.dataset.rows);
		const style = getComputedStyle(grid);
		const box = grid.getBoundingClientRect();
		const cellWidth = (box.width - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight)) / columns;
		const cellHeight = (box.height - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom)) / rows;
		const from = {
			x: Number(frame.dataset.x),
			y: Number(frame.dataset.y),
			w: Number(frame.dataset.w),
			h: Number(frame.dataset.h),
		};
		let cells = { ...from };

		const move = (event) => {
			const dx = Math.round((event.clientX - start.clientX) / cellWidth);
			const dy = Math.round((event.clientY - start.clientY) / cellHeight);
			if (resizing) {
				cells = {
					...from,
					w: Math.min(Math.max(from.w + dx, 1), columns - from.x),
					h: Math.min(Math.max(from.h + dy, 1), rows - from.y),
				};
			} else {
				cells = {
					...from,
					x: Math.min(Math.max(from.x + dx, 0), columns - from.w),
					y: Math.min(Math.max(from.y + dy, 0), rows - from.h),
				};
			}
			frame.style.gridColumn = `${cells.x + 1} / span ${cells.w}`;
			frame.style.gridRow = `${cells.y + 1} / span ${cells.h}`;
		};

		const drop = async () => {
			frame.removeEventListener('pointermove', move);
			frame.removeEventListener('lostpointercapture', drop);
			frame.classList.remove('is-dragging');
			if (cells.x !== from.x || cells.y !== from.y || cells.w !== from.w || cells.h !== from.h) {
				try {
					await page.invokeMethodAsync('Moved', Number(frame.dataset.index), cells.x, cells.y, cells.w, cells.h);
				} catch (ex) {
					console.error('[admin]', ex);
				}
			}
		};

		frame.setPointerCapture(start.pointerId);
		frame.classList.add('is-dragging');
		frame.addEventListener('pointermove', move);
		// Follows a release, a cancel, and the capture being lost any other way, so no drag is left half done.
		frame.addEventListener('lostpointercapture', drop);
	});
}
