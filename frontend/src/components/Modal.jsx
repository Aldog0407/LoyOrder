import useDialogKeyboard from './useDialogKeyboard.js';

/** Shared accessible modal: initial focus, Tab containment, Escape, and focus restoration. */
export default function Modal({ children, onClose, label, className = '' }) {
  const dialogRef = useDialogKeyboard(onClose);
  return <div className="backdrop" onMouseDown={event => {
    if (event.target === event.currentTarget) onClose?.();
  }}>
    <section ref={dialogRef} data-loy-dialog="true" tabIndex={-1}
      className={`modal ${className}`} role="dialog" aria-modal="true" aria-label={label}>
      <button type="button" className="close-button modal-close" onClick={onClose} aria-label={`Cerrar ${label}`} data-dialog-initial-focus>×</button>
      {children}
    </section>
  </div>;
}
