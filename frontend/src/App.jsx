import UiIcon from './components/UiIcon.jsx';
import { tipoToast } from './utils/notification.js';
import { useEffect } from 'react';
import { Navigate, Route, Routes, useLocation } from 'react-router';
import { useAuth } from './state/AuthContext.js';
import { rutaInicial } from './utils/auth-routing.js';
import ProtectedRoute, { PublicOnly } from './components/ProtectedRoute.jsx';
import AccessView from './views/AccessView.jsx';
import EmailAccessView from './views/EmailAccessView.jsx';
import OperatorView from './views/OperatorView.jsx';
import Navbar from './components/Navbar.jsx';
import CartDrawer from './components/CartDrawer.jsx';
import AdminConfig from './components/AdminConfig.jsx';
import MenuView from './views/MenuView.jsx';
import TrackingView from './views/TrackingView.jsx';
import StoredTrackingView from './views/StoredTrackingView.jsx';
import HistoryView from './views/HistoryView.jsx';
import AdminDashboard from './views/AdminDashboard.jsx';
import AdminUsuarios from './views/AdminUsuarios.jsx';
import ReportesView from './views/ReportesView.jsx';
import { useStore } from './state/StoreContext.jsx';
import { moverFocoConFlechas } from './utils/keyboardNavigation.js';

function Toast() {
  const { state, dispatch } = useStore();
  useEffect(() => {
    if (!state.toast) return;
    const timer = setTimeout(() => dispatch({ type: 'CLEAR_TOAST' }), 3200);
    return () => clearTimeout(timer);
  }, [state.toast, dispatch]);
  const tipo = tipoToast(state.toast);
  return <div id="toast-root" aria-live="polite" aria-atomic="true">
    {state.toast && <div className={`toast toast--with-icon ${tipo.clase}`} role={tipo.clase === 'error' || tipo.clase === 'warning' ? 'alert' : 'status'}>
      <UiIcon name={tipo.icono}/><span><strong className="toast-title">{tipo.texto}.</strong> {state.toast.message}</span>
    </div>}
  </div>;
}

export default function App() {
  const { state, dispatch } = useStore();
  const { usuario, avisoSesion } = useAuth();
  const { pathname } = useLocation();
  const titulo = pathname === '/login' ? 'Iniciar sesión' : pathname === '/registro' ? 'Registro' : pathname === '/operacion' ? 'Operación' : pathname.startsWith('/admin') ? 'Administración' : 'Pedidos';
  const count = state.cart.reduce((sum, item) => sum + item.quantity, 0);
  useEffect(() => { document.title = `${titulo} · LoyOrder`; }, [titulo]);
  useEffect(() => {
    const onKeyDown = event => {
      if (event.defaultPrevented || event.repeat) return;
      const isCartKey = event.key === 'F8' || (event.altKey && event.code === 'KeyC');
      if (usuario?.rol === 'CLIENTE' && isCartKey && !event.ctrlKey && !event.metaKey && !state.confirmandoPedido) {
        // Do not close the drawer while a nested confirmation or address modal is open.
        const dialogs = [...document.querySelectorAll('[data-loy-dialog="true"]')];
        if (dialogs.length && (!state.drawerOpen || dialogs.length > 1)) return;
        event.preventDefault();
        dispatch({ type: state.drawerOpen ? 'CLOSE_CART' : 'OPEN_CART' });
        return;
      }
      moverFocoConFlechas(event);
    };
    document.addEventListener('keydown', onKeyDown);
    return () => document.removeEventListener('keydown', onKeyDown);
  }, [usuario?.rol, state.drawerOpen, state.confirmandoPedido, dispatch]);

  return <><Navbar/>{usuario && avisoSesion && <div className="container" role="status">
    Tu sesión está por vencer. Si necesitas volver a entrar, puedes retomar el trabajo con tu misma cuenta.
  </div>}<Routes>
    <Route path="/" element={<Navigate replace to={rutaInicial(usuario)}/>}/>
    <Route path="/login" element={<PublicOnly><AccessView key="login" mode="login"/></PublicOnly>}/>
    <Route path="/registro" element={<PublicOnly><AccessView key="registro" mode="registro"/></PublicOnly>}/>
    <Route path="/verificar-correo" element={<PublicOnly><EmailAccessView key="verificar" mode="verificar"/></PublicOnly>}/>
    <Route path="/recuperar-contrasena" element={<PublicOnly><EmailAccessView key="recuperar" mode="recuperar"/></PublicOnly>}/>
    <Route path="/restablecer-contrasena" element={<PublicOnly><EmailAccessView key="restablecer" mode="restablecer"/></PublicOnly>}/>
    <Route path="/operacion" element={<ProtectedRoute roles={['OPERADOR']}><OperatorView/></ProtectedRoute>}/>
    <Route path="/menu" element={<ProtectedRoute roles={['CLIENTE']}><MenuView/></ProtectedRoute>}/>
    <Route path="/seguimiento" element={<ProtectedRoute roles={['CLIENTE']}><TrackingView/></ProtectedRoute>}/>
    <Route path="/consultar-pedido" element={<ProtectedRoute roles={['CLIENTE']}><StoredTrackingView key="consulta"/></ProtectedRoute>}/>
    <Route path="/seguimiento/:folio" element={<ProtectedRoute roles={['CLIENTE']}><StoredTrackingView key={pathname}/></ProtectedRoute>}/>
    <Route path="/historial" element={<ProtectedRoute roles={['CLIENTE']}><HistoryView/></ProtectedRoute>}/>
    <Route path="/admin" element={<ProtectedRoute roles={['ADMINISTRADOR']}><AdminDashboard/></ProtectedRoute>}/>
    <Route path="/admin/usuarios" element={<ProtectedRoute roles={['ADMINISTRADOR']}><AdminUsuarios/></ProtectedRoute>}/>
    <Route path="/admin/reportes" element={<ProtectedRoute roles={['ADMINISTRADOR']}><ReportesView/></ProtectedRoute>}/>
    <Route path="/admin/configuracion" element={<ProtectedRoute roles={['ADMINISTRADOR']}><AdminConfig/></ProtectedRoute>}/>
    <Route path="*" element={<Navigate replace to={rutaInicial(usuario)}/>}/>
  </Routes><footer className="site-footer"><div className="container"><span className="logo"><UiIcon name="logo" className="logo-mark"/>Loy<span>Order</span></span><p>Hecho con sabor y cariño · © 2026 LoyOrder · Íconos de <a href="https://www.flaticon.es/" target="_blank" rel="noopener noreferrer">Flaticon</a></p></div></footer>{usuario?.rol === 'CLIENTE' && <button className="cart-fab" aria-label="Abrir carrito (F8)" title="Carrito: F8 · Cerrar: Esc" onClick={() => dispatch({ type: 'OPEN_CART' })}><UiIcon name="cart"/><span className="sr-only">Abrir carrito</span>{count > 0 && <b>{count}</b>}</button>}{usuario?.rol === 'CLIENTE' && <CartDrawer/>}<Toast/>{usuario && <p className="shortcut-hint" role="note">Atajos: Shift + flechas para navegar · Esc para cerrar{usuario.rol === 'CLIENTE' ? ' · F8 para el carrito' : ''}</p>}</>;
}
