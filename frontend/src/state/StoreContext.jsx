import { createContext, useContext, useEffect, useReducer } from 'react';
import { initialize, reducer, STORAGE_KEY } from './storeLogic.js';

const StoreContext = createContext(null);

export function StoreProvider({ children }) {
  const [state, dispatch] = useReducer(reducer, undefined, initialize);
  useEffect(() => {
    try {
      const { drawerOpen: _drawer, toast: _toast, configDraft: _configDraft, checkoutOptions: _checkoutOptions, confirmandoPedido: _confirmandoPedido, ...persisted } = state;
      localStorage.setItem(STORAGE_KEY, JSON.stringify(persisted));
    } catch { /* Modo privado o almacenamiento deshabilitado. */ }
  }, [state]);
  return <StoreContext.Provider value={{ state, dispatch }}>{children}</StoreContext.Provider>;
}

// eslint-disable-next-line react-refresh/only-export-components
export function useStore() {
  const context = useContext(StoreContext);
  if (!context) throw new Error('useStore requiere StoreProvider');
  return context;
}
