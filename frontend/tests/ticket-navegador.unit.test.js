import test from 'node:test';
import assert from 'node:assert/strict';
import { puedeImprimirTicket, prepararTicketNavegador, imprimirTicketNavegador } from '../src/services/ticketNavegador.js';

const pedido = () => ({folio:'LY-123', tipoEntrega:'Recolección', total:230.5, articulos:[
  {cantidad:2,nombreProducto:'Tacos',variante:'Grandes'}, {cantidad:1,nombreProducto:'Agua',variante:null}]});

test('prepara ticket legible con folio, cantidades, precio y entrega', () => {
  const html = prepararTicketNavegador(pedido());
  assert.match(html,/LY-123/);
  assert.match(html,/2 × Tacos Grandes/);
  assert.match(html,/Recolección/);
  assert.match(html,/230[,.]50/);
});

test('escapa HTML del servidor para no ejecutar scripts en la ventana de impresión', () => {
  const html = prepararTicketNavegador({...pedido(),articulos:[{cantidad:1,nombreProducto:'<img src=x onerror=alert(1)>',variante:'<script>'}]});
  assert.doesNotMatch(html,/<script>|<img/);
  assert.match(html,/&lt;script&gt;/);
});

test('no imprime si faltan artículos/folio, existe bloqueo de UI o total inválido', () => {
  assert.equal(puedeImprimirTicket({...pedido(), articulos:[]}), false);
  assert.equal(puedeImprimirTicket(pedido(),true),false);
  assert.throws(()=>prepararTicketNavegador({...pedido(),total:NaN}),/Total/);
  assert.throws(()=>prepararTicketNavegador({...pedido(),articulos:[{nombreProducto:'X',cantidad:-1}]}),/Cantidad/);
});

test('dispara una sola impresión usando ventana simulada', () => {
  const calls=[];
  const ventana={document:{open:()=>calls.push('open'),write:html=>calls.push(html),close:()=>calls.push('close')},focus:()=>calls.push('focus'),print:()=>calls.push('print')};
  assert.equal(imprimirTicketNavegador(pedido(),{abrir:()=>ventana}),true);
  assert.equal(calls.filter(x=>x==='print').length,1);
  assert.match(calls[1],/Folio: LY-123/);
});

test('bloqueo del navegador informa error en lugar de fallo silencioso', () => {
  assert.throws(()=>imprimirTicketNavegador(pedido(),{abrir:()=>null}),/bloqueó/);
});
