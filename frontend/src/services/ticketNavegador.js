/** Ticket HTML de cortesía para impresión local. No reemplaza el comprobante POS del backend. */
const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, char => ({
  '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
}[char]));

export function puedeImprimirTicket(pedido, ocupado = false) {
  return !ocupado && !!pedido && typeof pedido.folio === 'string' && !!pedido.folio.trim() &&
    Array.isArray(pedido.articulos) && pedido.articulos.length > 0;
}

export function prepararTicketNavegador(pedido) {
  if (!puedeImprimirTicket(pedido)) throw new Error('No hay datos suficientes para imprimir el ticket.');
  const items = pedido.articulos.map(item => {
    const unidades = Number(item.cantidad);
    if (!Number.isSafeInteger(unidades) || unidades <= 0) throw new Error('Cantidad inválida en el ticket.');
    return `<li>${unidades} × ${escapeHtml(item.nombreProducto ?? 'Producto')} ${escapeHtml(item.variante ?? '')}</li>`;
  }).join('');
  const total = Number(pedido.total);
  if (!Number.isFinite(total) || total < 0) throw new Error('Total del ticket inválido.');
  const tipo = escapeHtml(pedido.tipoEntrega ?? 'No indicado');
  return `<!doctype html><html lang="es"><head><meta charset="utf-8"/><title>Ticket ${escapeHtml(pedido.folio)}</title>
<style>body{font:14px monospace;max-width:300px;margin:20px auto}li{margin:5px 0}h1{text-align:center;font-size:18px}@media print{body{margin:0}}</style></head>
<body><h1>LoyOrder</h1><p>Folio: ${escapeHtml(pedido.folio)}</p><p>Entrega: ${tipo}</p>
<ul>${items}</ul><strong>Total: ${new Intl.NumberFormat('es-MX',{style:'currency',currency:'MXN'}).format(total)}</strong>
<p>Comprobante de pedido. No es factura.</p></body></html>`;
}

/** Ventana inyectable: evita dependencias de DOM en pruebas y maneja bloqueadores de popups. */
export function imprimirTicketNavegador(pedido, { abrir = (...args) => window.open(...args) } = {}) {
  const html = prepararTicketNavegador(pedido);
  const ventana = abrir('', '_blank');
  if (!ventana?.document?.write || !ventana?.print) throw new Error('El navegador bloqueó la ventana de impresión.');
  ventana.document.open?.();
  ventana.document.write(html);
  ventana.document.close?.();
  ventana.focus?.();
  ventana.print();
  return true;
}
