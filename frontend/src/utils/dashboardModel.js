/** Adaptación pura de la respuesta de Req. 19. No inventa métricas faltantes. */
export function normalizarDashboard(datos) {
  if (!datos || typeof datos !== 'object') throw new Error('Respuesta del dashboard inválida.');
  for (const campo of ['ventasDia', 'pedidosPendientes', 'pedidosEntregados']) {
    if (typeof datos[campo] !== 'number' || !Number.isFinite(datos[campo]) || datos[campo] < 0) {
      throw new Error(`Indicador inválido: ${campo}.`);
    }
  }
  if (!Number.isInteger(datos.pedidosPendientes) || !Number.isInteger(datos.pedidosEntregados)) {
    throw new Error('Los conteos de pedidos deben ser enteros.');
  }
  if (!Array.isArray(datos.productosMasVendidos)) throw new Error('Falta la lista de productos más vendidos.');
  const productos = datos.productosMasVendidos.map(p => {
    if (!Number.isSafeInteger(p.idVariante) || p.idVariante <= 0 ||
        typeof p.producto !== 'string' || !p.producto.trim() ||
        !Number.isSafeInteger(p.unidades) || p.unidades < 0 ||
        !Number.isFinite(p.importe) || p.importe < 0) throw new Error('Producto más vendido inválido.');
    return { ...p, variante: p.variante ?? '' };
  });
  return { ...datos, productosMasVendidos: productos };
}

/** Estados modelados por separado para distinguir vacío de error de comunicación. */
export function estadoDashboard({ cargando = false, error = '', datos = null }) {
  if (cargando) return 'cargando';
  if (error) return 'error';
  if (!datos) return 'sin-datos';
  return datos.productosMasVendidos.length ? 'con-ventas' : 'sin-ventas';
}
