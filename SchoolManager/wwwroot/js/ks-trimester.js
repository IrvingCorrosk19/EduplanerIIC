(function (global) {
    function slot(name) {
        const n = (name || '').toString().trim().toUpperCase();
        if (['1T', 'T1', 'I', '1', 'PRIMERO', '1RO', '1ER'].indexOf(n) >= 0) return 0;
        if (['2T', 'T2', 'II', '2', 'SEGUNDO', '2DO'].indexOf(n) >= 0) return 1;
        if (['3T', 'T3', 'III', '3', 'TERCERO', '3RO', '3ER'].indexOf(n) >= 0) return 2;
        if (n.indexOf('III') >= 0 || n.indexOf('TERCER') >= 0) return 2;
        if (n.indexOf('II') >= 0 || n.indexOf('SEGUNDO') >= 0) return 1;
        if (n === 'I' || n.indexOf('PRIMER') >= 0) return 0;
        return -1;
    }

    function pickAnnual(trimesterData) {
        const out = [null, null, null];
        Object.keys(trimesterData || {}).forEach(function (k) {
            const s = slot(k);
            if (s >= 0 && trimesterData[k] !== undefined && trimesterData[k] !== null) {
                out[s] = trimesterData[k];
            }
        });
        return out;
    }

    function assignFinal(est, trimester, nota) {
        const s = slot(trimester);
        if (s === 0) est.t1 = nota;
        else if (s === 1) est.t2 = nota;
        else if (s === 2) est.t3 = nota;
    }

    global.KsTrimester = { slot: slot, pickAnnual: pickAnnual, assignFinal: assignFinal };
})(window);
