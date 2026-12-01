import { isValidPin, normalizeAddress } from './address.js';
import { paymentCatalog } from '../config/defaults.js';
import { esItemValido } from './carrito.js';
import { shippingFee } from './restaurant.js';

export const deliveryOptions = [
  { id: 'local', label: 'Recoger en local', icon: 'store' },
  { id: 'domicilio', label: 'A domicilio', icon: 'delivery' },
];

// Una sola fuente de verdad para el resumen y el pedido persistido.
export function checkoutTotals(state) {
  const subtotal = state.cart.reduce((sum, item) => sum + Math.round(item.price * 100) * item.quantity, 0) / 100;
  const costo = state.checkoutOptions ? (state.delivery === 'domicilio' ? state.checkoutOptions.costoEnvio : 0) : shippingFee(state.config, state.delivery);
  const shipping = Math.round(costo * 100) / 100;
  return { subtotal, shipping, total: Math.round((subtotal + shipping) * 100) / 100 };
}

/** Iconography is derived from the server's human-readable method name, not its ID. */
export function iconoMetodoPago(nombre = '') {
  const text = String(nombre).normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  if (/efectivo|cash|contado/.test(text)) return 'cash';
  if (/tarjeta|credito|debito|card|visa|mastercard/.test(text)) return 'card';
  if (/digital|transferencia|qr|wallet|mercado pago|spei/.test(text)) return 'digital';
  return 'digital'; // Neutral generic payment icon for unknown server labels
}

export function enabledPayments(state) {
  if (state.checkoutOptions) return state.checkoutOptions.metodosPago.map(pago => ({ id: String(pago.id), label: pago.nombre, icon: iconoMetodoPago(pago.nombre) }));
  return paymentCatalog.filter(method => state.config.paymentMethods[method.id] === true);
}

export function validateCheckout(state) {
  if (!state.cart.length) return 'El carrito está vacío.';
  if (state.cart.some(item => !esItemValido(item))) return 'Revisa los productos y cantidades del carrito.';
  if (!deliveryOptions.some(option => option.id === state.delivery)) return 'Selecciona una modalidad de entrega.';
  if (state.delivery === 'domicilio' && (typeof state.address !== 'string' || state.address.trim().length < 8)) return 'Ingresa una dirección de entrega completa.';
  if (state.delivery === 'domicilio' && !isValidPin(state.pin)) return 'Selecciona la ubicación en el mapa.';
  if (state.delivery === 'domicilio' && !normalizeAddress(state.address, state.pin)) return 'Revisa la dirección de entrega.';
  if (!enabledPayments(state).some(method => method.id === state.payment)) return 'Selecciona un método de pago habilitado.';
  if (Object.values(checkoutTotals(state)).some(value => !Number.isFinite(value) || value < 0)) return 'Los importes del pedido no son válidos.';
  return null;
}

// Generar fuera del reducer: React StrictMode puede invocar el reducer dos veces.
// Firma local para impedir confirmar si el carrito cambió durante la consulta asíncrona.
export function firmaCheckout(state) {
  return JSON.stringify({ cart: state.cart, delivery: state.delivery, payment: state.payment,
    address: state.address, pin: state.pin, shipping: state.config.shipping,
    paymentMethods: state.config.paymentMethods, checkoutOptions: state.checkoutOptions, checkoutAddress: state.checkoutAddress });
}

export function createPlaceOrderAction(firmaValidada) {
  // getRandomValues también funciona en HTTP local/red, a diferencia de randomUUID
  // en algunos contextos no seguros. UUID v4 con 122 bits aleatorios.
  const bytes = globalThis.crypto.getRandomValues(new Uint8Array(16));
  bytes[6] = (bytes[6] & 15) | 64;
  bytes[8] = (bytes[8] & 63) | 128;
  const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('');
  const uuid = `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
  return { type: 'PLACE_ORDER', folio: `LY-${uuid.toUpperCase()}`, createdAt: new Date().toISOString(), firmaValidada };
}

// Transición pura: conserva el contrato id/delivery/payment/total/status existente.
export function placeOrderState(state, action) {
  // Acciones repetidas no deben crear otro pedido ni vaciar un carrito nuevo.
  if (state.orders.some(order => order.id === action.folio || order.folio === action.folio)) return state;
  const error = validateCheckout(state);
  // No se puede registrar un pedido sin consultar el catálogo vigente antes.
  const firmaIncorrecta = !action.firmaValidada || action.firmaValidada !== firmaCheckout(state);
  if (error || firmaIncorrecta || !/^LY-[0-9A-F]{8}-[0-9A-F]{4}-4[0-9A-F]{3}-[89AB][0-9A-F]{3}-[0-9A-F]{12}$/.test(action.folio || '') || !Number.isFinite(Date.parse(action.createdAt))) {
    return { ...state, toast: { id: action.folio, message: error || (firmaIncorrecta ? 'El carrito cambió o falta comprobar la disponibilidad. Intenta de nuevo.' : 'No se pudo generar el folio.'), error: true } };
  }
  const method = enabledPayments(state).find(payment => payment.id === state.payment);
  const order = {
    id: action.folio,
    folio: action.folio,
    createdAt: action.createdAt,
    date: new Date(action.createdAt).toLocaleDateString('es-MX', { day: '2-digit', month: 'short', year: 'numeric' }),
    items: state.cart.map(item => ({ ...item })),
    ...checkoutTotals(state),
    delivery: state.delivery,
    address: state.delivery === 'domicilio' ? state.address.trim() : null,
    pin: state.delivery === 'domicilio' && state.pin ? { ...state.pin } : null,
    payment: state.payment,
    paymentLabel: method.label,
    loyverseType: method.loyverseType,
    status: 0,
    rated: false,
  };
  return {
    ...state,
    orders: [order, ...state.orders],
    activeOrderId: order.id,
    cart: [],
    drawerOpen: false,
    toast: { id: order.id, message: `Pedido ${order.folio} registrado.`, error: false },
  };
}
