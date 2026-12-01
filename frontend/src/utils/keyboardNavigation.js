/** Navegación accesible: el diálogo superior siempre tiene prioridad. */
export const CONTROL_SELECTOR = 'a[href], button:not([disabled]), input:not([disabled]):not([type="hidden"]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';
const ARROWS = new Set(['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown']);
const EDITABLE_SELECTOR = 'input, textarea, select, [contenteditable], [role="textbox"], [role="combobox"], [role="spinbutton"], [role="slider"]';

function visibles(root, selector) {
  return [...root.querySelectorAll(selector)].filter(node =>
    !node.disabled && !node.hidden && !node.closest('[inert], [aria-hidden="true"]') &&
    node.getClientRects().length > 0 && node.getAttribute('aria-hidden') !== 'true'
  );
}

/** Shift + Flechas: solo mueve el foco fuera de controles editables.
 * preventDefault impide seleccionar texto al desplazar el foco.
 * El diálogo superior tiene prioridad sobre el contenido de fondo.
 */
export function moverFocoConFlechas(event, { documentRef = document } = {}) {
  if (!event.shiftKey || event.altKey || event.ctrlKey || event.metaKey || !ARROWS.has(event.key) || event.defaultPrevented) return false;
  if (event.target?.closest?.(EDITABLE_SELECTOR)) return false;

  const dialogs = [...documentRef.querySelectorAll('[data-loy-dialog="true"]')];
  const dialog = dialogs.at(-1);
  const main = documentRef.querySelector('main');
  const root = dialog || main;
  if (!root) return false;

  // Categorías y platillos conservan los atajos específicos del menú.
  // En los demás paneles se recorre el conjunto de controles disponibles.
  const horizontal = event.key === 'ArrowLeft' || event.key === 'ArrowRight';
  const category = !dialog && horizontal ? visibles(root, '[data-loy-category]') : [];
  const products = !dialog && !horizontal ? visibles(root, '[data-loy-product]:not([disabled])') : [];
  const controls = category.length ? category : products.length ? products : visibles(root, CONTROL_SELECTOR);
  if (!controls.length) return false;

  const active = documentRef.activeElement;
  const current = controls.findIndex(node => node === active || node.contains?.(active));
  const forward = event.key === 'ArrowRight' || event.key === 'ArrowDown';
  const next = current < 0 ? (forward ? 0 : controls.length - 1)
    : (current + (forward ? 1 : -1) + controls.length) % controls.length;
  event.preventDefault();
  controls[next].focus({ preventScroll: false });
  return true;
}
