import { peticionAutenticada } from '../auth.js';

// 7.2.20 · CU-18 Comandas por estación. La comanda normal sale sola al aceptar el pedido y la adicional o de anulación
// al modificarlo en preparación; desde aquí el operador adelanta el pedido o reintenta las comandas que fallaron.
const ruta = (folio, sufijo) => `/operacion/pedidos/${encodeURIComponent(folio)}/${sufijo}`;

export const adelantarPedido = folio => peticionAutenticada(ruta(folio, 'prioritario'), null);
export const reintentarComandas = folio => peticionAutenticada(ruta(folio, 'comandas/reintentar'), null);

/** Mensaje para el operador a partir de { enviadas, fallidas, avisos } (o de la respuesta al aceptar, que lo trae en `comandas`). */
export function avisoComandas(respuesta) {
  const r = respuesta?.comandas ?? respuesta;
  if (!r || typeof r.enviadas !== 'number') return '';
  const partes = [];
  if (r.enviadas > 0) partes.push(r.enviadas === 1 ? '1 comanda impresa.' : `${r.enviadas} comandas impresas.`);
  if (Array.isArray(r.avisos)) partes.push(...r.avisos);
  return partes.join(' ');
}
