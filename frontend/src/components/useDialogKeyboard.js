import { useEffect, useRef } from 'react';

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';
function visibles(dialog) {
  return [...dialog.querySelectorAll(FOCUSABLE)].filter(el =>
    !el.closest('[inert]') && el.getClientRects().length > 0 &&
    el.getAttribute('aria-hidden') !== 'true' && !el.hidden
  );
}
function dialogSuperior() {
  return [...document.querySelectorAll('[data-loy-dialog="true"]')].at(-1);
}

/** Enfoca el diálogo activo, contiene Tab y devuelve el foco al disparador original. */
export default function useDialogKeyboard(onClose, active = true) {
  const ref = useRef(null);
  const closeRef = useRef(onClose);
  closeRef.current = onClose;

  useEffect(() => {
    if (!active || !ref.current) return undefined;
    const dialog = ref.current;
    const trigger = document.activeElement;
    const initial = dialog.querySelector('[data-dialog-initial-focus]');
    (initial?.matches(':not([disabled])') ? initial : visibles(dialog)[0] || dialog)?.focus({ preventScroll: true });

    const keydown = event => {
      if (dialogSuperior() !== dialog) return;
      if (event.key === 'Escape') {
        if (event.defaultPrevented) return;
        event.preventDefault();
        event.stopPropagation();
        closeRef.current?.();
      } else if (event.key === 'Tab') {
        const controls = visibles(dialog);
        if (!controls.length) { event.preventDefault(); dialog.focus(); return; }
        const first = controls[0], last = controls.at(-1);
        if (event.shiftKey && (document.activeElement === first || document.activeElement === dialog || !dialog.contains(document.activeElement))) {
          event.preventDefault(); last.focus();
        } else if (!event.shiftKey && (document.activeElement === last || !dialog.contains(document.activeElement))) {
          event.preventDefault(); first.focus();
        }
      }
    };
    const focusin = event => {
      if (dialogSuperior() === dialog && !dialog.contains(event.target)) {
        (visibles(dialog)[0] || dialog).focus({ preventScroll: true });
      }
    };
    document.addEventListener('keydown', keydown);
    document.addEventListener('focusin', focusin);
    return () => {
      document.removeEventListener('keydown', keydown);
      document.removeEventListener('focusin', focusin);
      queueMicrotask(() => {
        const fallback = document.querySelector('.cart-top, .cart-fab, [data-loy-product]');
        const destination = trigger?.isConnected ? trigger : fallback;
        if (destination?.isConnected) destination.focus?.({ preventScroll: true });
      });
    };
  }, [active]);
  return ref;
}
