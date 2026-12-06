import test from 'node:test';
import assert from 'node:assert/strict';
import { adelantarPedido, avisoComandas } from '../src/services/comandas.js';

// 7.2.20 · CU-18 comandas por estación desde el panel del operador.
test('aviso de comandas al aceptar, adelantar o reintentar', () => {
  assert.equal(avisoComandas({ folio: 'LY-1', estado: 'Enviado' }), '');
  assert.equal(avisoComandas({ folio: 'LY-1', estado: 'En preparación', comandas: { enviadas: 2, fallidas: 0, avisos: [] } }), '2 comandas impresas.');
  assert.equal(avisoComandas({ enviadas: 1, fallidas: 1, avisos: ['La comanda de Postres no se imprimió.'] }),
    '1 comanda impresa. La comanda de Postres no se imprimió.');
  assert.equal(avisoComandas({ enviadas: 0, fallidas: 0, avisos: ['No hay comandas pendientes ni fallidas en este pedido.'] }),
    'No hay comandas pendientes ni fallidas en este pedido.');
});

test('adelantar sin sesión no llama a la API', async () => {
  const previo = globalThis.fetch;
  let llamadas = 0;
  globalThis.fetch = async () => { llamadas++; return new Response('{}', { status: 200 }); };
  try { await assert.rejects(adelantarPedido('LY-1'), /Inicia sesión/); }
  finally { globalThis.fetch = previo; }
  assert.equal(llamadas, 0);
});
