import test from 'node:test';
import assert from 'node:assert/strict';
import { buscarDirecciones, reverseGeocodeDetalle, normalizarSugerencias, extraerComponentes } from '../src/services/geocodingService.js';
import { normalizeAddress } from '../src/utils/address.js';

const response = { features: [{ properties: { full_address: 'Calle 20, Centro, Xalapa', street: 'Calle 20', address_number: '8', coordinates: { longitude: -96.9, latitude: 19.5 } } }] };

test('geocodificación inversa no inventa número y preserva campos oficiales', async () => {
  const resolved = await reverseGeocodeDetalle(-96.9,19.5,undefined,{token:'pk.mock',fetchImpl: async()=>({ok:true,json:async()=>response})});
  assert.equal(resolved.address,'Calle 20, Centro, Xalapa');
  assert.deepEqual(resolved.checkoutAddress,{calle:'Calle 20',numero:'8'});
  assert.deepEqual(extraerComponentes({ properties: {} }),{calle:'',numero:''});
});

test('búsqueda abortada no reutiliza sugerencias caducadas', async () => {
  const controller = new AbortController();
  const request = buscarDirecciones('Calle 20',{token:'pk.mock',signal:controller.signal,fetchImpl: async (_url,{signal})=>{
    controller.abort();
    if (signal.aborted) throw Object.assign(new Error('aborted'),{name:'AbortError'});
    return {ok:true,json:async()=>response};
  }});
  await assert.rejects(request,{name:'AbortError'});
});

test('error de red no se presenta como rate limit HTTP 429', async () => {
  await assert.rejects(buscarDirecciones('Calle 20',{token:'pk.mock',fetchImpl: async()=>{throw new Error('offline');}}),
    error=>error.status!==429 && /No hay conexión/.test(error.message));
});

test('sugerencia no válida no crea marcador persistible', () => {
  assert.deepEqual(normalizarSugerencias([{properties:{full_address:'Xalapa',coordinates:{longitude:300,latitude:19}}}]),[]);
  assert.equal(normalizeAddress('Calle 20, Centro',null),null);
});
