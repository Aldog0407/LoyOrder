import useDialogKeyboard from './useDialogKeyboard.js';
import { useStore } from '../state/StoreContext.jsx';
import CartFlow from './CartFlow.jsx';

/** El drawer solo controla el contenedor; CartFlow implementa el checkout. */
export default function CartDrawer() {
  const { state, dispatch } = useStore();
  const dialogRef = useDialogKeyboard(() => { if (!state.confirmandoPedido) dispatch({ type: 'CLOSE_CART' }); }, state.drawerOpen);
  if (!state.drawerOpen) return null;
  const close = () => { if (!state.confirmandoPedido) dispatch({ type: 'CLOSE_CART' }); };
  const count = state.cart.reduce((sum, item) => sum + item.quantity, 0);
  return (
    <div className="backdrop drawer-backdrop" onMouseDown={event => {
      if (event.target === event.currentTarget) close();
    }}>
      <aside ref={dialogRef} data-loy-dialog="true" tabIndex={-1} className="cart-drawer" role="dialog" aria-modal="true" aria-label="Tu carrito">
        <div className="drawer-header">
          <div><span className="eyebrow orange">TU SELECCIÓN</span><h2>Tu carrito ({count})</h2></div>
          <button className="close-button" disabled={state.confirmandoPedido} onClick={close} aria-label="Cerrar carrito" data-dialog-initial-focus>×</button>
        </div>
        <p className="cart-shortcut-note" role="note">Atajos: F8 para cerrar · Esc para volver · Shift + flechas para recorrer el carrito.</p>
        <CartFlow onClose={close}/>
      </aside>
    </div>
  );
}
