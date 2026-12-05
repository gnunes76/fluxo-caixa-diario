// Teste de carga do requisito: 50 req/s no consolidado, com no máximo 5% de perda.
// Executar: docker compose --profile carga run --rm k6
import http from 'k6/http';
import { check } from 'k6';

const LANC = __ENV.LANCAMENTOS_URL || 'http://localhost:8080';
const CONS = __ENV.CONSOLIDADO_URL || 'http://localhost:8081';

export const options = {
  scenarios: {
    pico: {
      executor: 'constant-arrival-rate',
      rate: 50,              // 50 requisições...
      timeUnit: '1s',        // ...por segundo
      duration: '60s',
      preAllocatedVUs: 20,
      maxVUs: 100,
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.05'],    // requisito: perda <= 5%
    http_req_duration: ['p(95)<300'],  // meta interna de latência
  },
};

export function setup() {
  const resp = http.post(`${LANC}/dev/token`, JSON.stringify({ comercianteId: 'comerciante-carga' }),
    { headers: { 'Content-Type': 'application/json' } });
  const token = resp.json('token');
  // "Hoje" no fuso do comerciante (ADR-0009): Brasília, UTC−3 (sem horário de verão desde 2019).
  const hoje = new Date(Date.now() - 3 * 60 * 60 * 1000).toISOString().slice(0, 10);
  const headers = { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` };
  for (let indice = 0; indice < 10; indice++) {
    http.post(`${LANC}/lancamentos`, JSON.stringify({
      tipo: indice % 3 === 0 ? 'Debito' : 'Credito', valor: 10 + indice, dataCompetencia: hoje, descricao: `carga ${indice}`,
    }), { headers });
  }
  return { token, hoje };
}

export default function (dados) {
  const resp = http.get(`${CONS}/consolidado/${dados.hoje}`,
    { headers: { Authorization: `Bearer ${dados.token}` } });
  check(resp, { 'status 200': (resposta) => resposta.status === 200 });
}
