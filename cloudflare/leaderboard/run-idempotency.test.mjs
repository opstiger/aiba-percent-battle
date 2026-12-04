import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';
import { test } from 'node:test';
import worker from './worker.js';

test('run submission retries keep the first result and are scoped to the authenticated player', async () => {
    const db = new DatabaseSync(':memory:');
    try {
        db.exec(readFileSync(new URL('./schema.sql', import.meta.url), 'utf8'));
        const env = {
            DB: {
                prepare(sql) {
                    const statement = db.prepare(sql);
                    return {
                        bind(...args) {
                            return {
                                first: () => statement.get(...args),
                                run: () => statement.run(...args),
                                all: () => ({ results: statement.all(...args) })
                            };
                        }
                    };
                }
            }
        };

        async function request(path, payload, auth = {}) {
            // The URL is only input to the Worker router. These requests never use the network.
            const options = payload ? {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', ...auth },
                body: JSON.stringify(payload)
            } : {};
            const response = await worker.fetch(new Request('https://aiba-test.invalid' + path, options), env);
            return { status: response.status, data: await response.json() };
        }

        async function player(installId) {
            const { status, data } = await request('/v1/players', { install_id: installId });
            assert.equal(status, 200);
            return { Authorization: 'Bearer ' + data.player_token, 'X-AIBA-Player-ID': data.player_id };
        }

        const firstPlayer = await player('fixture-install-a');
        const secondPlayer = await player('fixture-install-b');
        const run = {
            mode: 'rack-rush', variant: 'classic', difficulty: 'normal', control: 'touch',
            total: 4, attempts: 3, makes: 2, elapsedMs: 30000
        };
        const submit = (payload, auth = firstPlayer) => request('/v1/runs', payload, auth);
        const keyedRun = { ...run, client_run_id: 'one-finished-local-run' };

        assert.equal((await submit(keyedRun, {})).status, 401);
        assert.equal((await submit({ ...run, client_run_id: '' })).status, 400);

        const results = await Promise.all(Array.from({ length: 5 }, () => submit(keyedRun)));
        const savedId = results[0].data.run_id;
        assert.ok(savedId);
        for (const result of results) {
            assert.equal(result.status, 200);
            assert.equal(result.data.run_id, savedId);
            assert.equal(result.data.total, 1);
        }

        const retry = await submit({ ...keyedRun, total: 99, difficulty: 'hard' });
        assert.equal(retry.status, 200);
        assert.equal(retry.data.run_id, savedId);
        assert.equal(retry.data.scope.difficulty, 'normal');
        const saved = db.prepare('SELECT score, difficulty FROM runs WHERE id=?').get(savedId);
        assert.equal(saved.score, 4);
        assert.equal(saved.difficulty, 'normal');

        const distinctRun = await submit({ ...keyedRun, client_run_id: 'a-second-local-run' });
        const otherPlayerRun = await submit(keyedRun, secondPlayer);
        const legacyRuns = [await submit(run), await submit(run)];
        for (const result of [distinctRun, otherPlayerRun, ...legacyRuns]) assert.equal(result.status, 200);
        assert.equal(new Set([savedId, distinctRun.data.run_id, otherPlayerRun.data.run_id,
            ...legacyRuns.map(result => result.data.run_id)]).size, 5);

        const board = await request('/v1/leaderboards?mode=rack-rush&variant=classic');
        assert.equal(board.status, 200);
        assert.equal(board.data.rows.length, 5);
    } finally {
        db.close();
    }
});
