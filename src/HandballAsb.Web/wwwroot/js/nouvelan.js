/*
 * Décors animés du style Nouvel An : compte à rebours, résolution du jour, flûtes de champagne et feux d'artifice.
 * applyAppStyle (index.html) les démarre et les retire avec setNouvelAn(actif).
 * Purement décoratif : lit le DOM des cartes, n'écrit aucune donnée.
 */
(function () {
    "use strict";
    var root = document.documentElement;
    var reduced = matchMedia("(prefers-reduced-motion: reduce)").matches;

    /* ---------- Compte à rebours, posé dans .header-divider (div vide de l'app) ---------- */
    // En janvier, on souhaite la nouvelle année au lieu de compter jusqu'à la suivante.
    var lastSeconds = 0;

    function two(n) { return String(n).padStart(2, "0"); }
    function set(el, text) { if (el.textContent !== text) { el.textContent = text; } }

    // Ordre volontairement mélangé (une par jour, à la suite) : ne pas regrouper par poste.
    var RESOLUTIONS = [
        "j'accuse la résine, même quand il n'y en a pas.",
        "moi, coach, je remercie l'arbitre. Il faudra m'aider pour le motif.",
        "moi, pivot, mon bloc tient autrement que par politesse de l'adversaire.",
        "je connais enfin les combinaisons qu'on répète depuis septembre.",
        "moi, ailier, je tire depuis l'angle zéro seulement les jours fériés.",
        "je découvre que la défense fait aussi partie du match.",
        "moi, pivot, j'attrape un ballon sur deux. Sur deux passes, pas sur deux saisons.",
        "je tire dans le cadre.",
        "moi, ailier, je pars en contre-attaque avant que l'action soit finie, pas le match.",
        "moi, coach, je fais confiance à mes joueurs. Les yeux fermés, pour ne pas voir.",
        "moi, gardien, je touche le ballon avant le filet, pour changer.",
        "j'arrive avant l'échauffement.",
        "je ne mets plus 80 % de résine sur le ballon et 20 % sur les copains.",
        "je ne tente qu'une roucoulette par match.",
        "j'avais répondu Présent, c'est l'application qui a buggé.",
        "moi, pivot, je pose un écran sur un adversaire, pas sur mon arrière.",
        "moi, arrière, je compte mes tirs ratés aussi fidèlement que mes buts.",
        "moi, coach, je garde un temps mort pour moi, histoire de respirer.",
        "je passe le ballon (parfois).",
        "moi, gardien, je plonge du même côté que le ballon, au moins une fois.",
        "je fais une passe avant la fin de saison.",
        "moi, arrière, je fais une passe au pivot avant qu'il prenne sa retraite.",
        "je reviens en défense.",
        "j'arrête de viser le gardien.",
        "moi, gardien, je quitte ma ligne sans me faire lober comme un débutant.",
        "je cadre au moins les tirs à l'échauffement.",
        "je transpire avant la troisième mi-temps.",
        "je lave les chasubles au moins une fois.",
        "je ne confonds plus contre-attaque et promenade.",
        "je rate exprès, pour mettre notre gardien en confiance.",
        "moi, ailier, je découvre que la contre-attaque se fait en courant.",
        "je conteste l'arbitre, mais avec le sourire.",
        "je réponds avant la veille.",
        "moi, arrière, je me souviens que j'ai un ailier. Deux, même.",
        "ce ne sera jamais ma faute, c'est la passe."
    ];

    // « Une autre » avance dans la liste, jusqu'au prochain rechargement.
    var skipped = 0;

    function paintHero(host) {
        if (!host.querySelector(".nye-year")) {
            host.innerHTML = '<div class="nye-year"><i></i></div><p class="nye-count"></p><p class="nye-resolution"><small>Résolution du jour</small><span></span><button type="button" class="nye-again">↻ Une autre</button></p>';
        }
        var now = new Date();
        var newYear = now.getMonth() === 0;
        var year = now.getFullYear() + (newYear ? 0 : 1);
        var s = newYear ? 0 : Math.ceil((new Date(year, 0, 1) - now) / 1000);
        var days = Math.floor(s / 86400);
        var clock = two(Math.floor(s / 3600) % 24) + ":" + two(Math.floor(s / 60) % 60) + ":" + two(s % 60);
        set(host.querySelector(".nye-year i"), s === 0 ? String(year) : days > 0 ? "J−" + days : clock);
        set(host.querySelector(".nye-count"), s === 0 ? "Bonne année !" : days > 0 ? year + " dans " + days + " j " + clock : "avant " + year);
        // Celle du jour est la même pour tout le monde.
        var day = Math.round(Date.UTC(now.getFullYear(), now.getMonth(), now.getDate()) / 86400000);
        set(host.querySelector(".nye-resolution span"), "En " + year + ", " + RESOLUTIONS[(day + skipped) % RESOLUTIONS.length]);
        // Salve au passage de minuit seulement, pas à chaque ouverture en janvier.
        if (s === 0 && lastSeconds > 0) {
            root.setAttribute("data-nye-midnight", "");
            for (var i = 0; i < 14; i++) {
                setTimeout(function () { celebrate(innerWidth * rnd(.12, .88), innerHeight * rnd(.15, .6)); }, i * 260);
            }
        }
        lastSeconds = s;
    }

    /* ---------- Flûte : liquide, mousse et bulles dessinés dans un canvas par carte ---------- */
    // Sa propre présence remplit la moitié (acquise d'office à l'Entraîneur/Admin, reconnu à son menu) ; les autres Présents, sur FULL, l'autre moitié. Coordonnées du dessin : la flûte fait 38×94, la calice va de
    // y=1 à y=56 ; PAD laisse la place du jet au-dessus. Pas de flûte sans décompte (annulé, non daté).
    var FULL = 15, W = 38, PAD = 44, H = PAD + 94, SCALE = 52 / 38, POUR = 5.5;
    var BOWL = new Path2D("M7 1C4 27 7 51 19 56 31 51 34 27 31 1Z");

    // Abscisse de la paroi gauche à la hauteur y (la droite est symétrique).
    function wall(y) {
        var lo = 0, hi = 1;
        for (var i = 0; i < 14; i++) {
            var t = (lo + hi) / 2, u = 1 - t;
            var py = y <= 1 ? 1 : u * u * u + 3 * u * u * t * 27 + 3 * u * t * t * 51 + t * t * t * 56;
            if (py < y) { lo = t; } else { hi = t; }
        }
        var k = 1 - lo;
        return k * k * k * 7 + 3 * k * k * lo * 4 + 3 * k * lo * lo * 7 + lo * lo * lo * 19;
    }

    function dot(ctx, x, y, r, fill, stroke) {
        ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2);
        if (fill) { ctx.fillStyle = fill; ctx.fill(); }
        if (stroke) { ctx.strokeStyle = stroke; ctx.lineWidth = .25; ctx.stroke(); }
    }

    function many(n, make) { return Array.from({ length: n }, make); }

    /* ---------- « Absent » : une balle de hand brise la flûte, qui reste cassée ---------- */
    var IMPACT = .45, debris = [];
    // Ce qui reste du calice (sous la cassure) et le morceau du haut, en coordonnées du dessin.
    var STUMP = new Path2D("M0 30L9 38 13 31 18 44 23 34 27 40 38 27V60H0Z");
    var SHARDS = [[[-6, 90], [2, 84], [5, 92]], [[30, 92], [34, 85], [39, 91]], [[25, 93], [28, 89], [31, 93]]];

    function shape(ctx, points) {
        ctx.beginPath();
        points.forEach(function (p, i) { ctx[i ? "lineTo" : "moveTo"](p[0], p[1]); });
        ctx.closePath();
    }

    function drawBroken(ctx) {
        // Flaque de champagne au pied.
        ctx.fillStyle = "rgba(247, 189, 69, .55)";
        ctx.beginPath(); ctx.ellipse(19, 92, 18, 1.8, 0, 0, Math.PI * 2); ctx.fill();

        ctx.save();
        ctx.clip(STUMP);
        ctx.fillStyle = "rgba(200, 212, 255, .10)"; ctx.fill(BOWL);
        ctx.strokeStyle = "rgba(226, 232, 255, .6)"; ctx.lineWidth = .7; ctx.stroke(BOWL);
        ctx.fillStyle = "#e9a532"; ctx.save(); ctx.clip(BOWL); ctx.fillRect(0, 50, W, 8); ctx.restore();
        ctx.restore();

        // Arête de la cassure et fêlures.
        ctx.save();
        ctx.clip(BOWL);
        ctx.strokeStyle = "#fff"; ctx.lineWidth = .8; ctx.lineJoin = "miter";
        ctx.beginPath(); ctx.moveTo(0, 30); [[9, 38], [13, 31], [18, 44], [23, 34], [27, 40], [38, 27]].forEach(function (p) { ctx.lineTo(p[0], p[1]); }); ctx.stroke();
        ctx.lineWidth = .45;
        ctx.beginPath(); ctx.moveTo(18, 44); ctx.lineTo(16, 49); ctx.lineTo(19, 55); ctx.moveTo(16, 49); ctx.lineTo(11, 50); ctx.moveTo(27, 40); ctx.lineTo(25, 47); ctx.stroke();
        ctx.restore();

        ctx.strokeStyle = "rgba(226, 232, 255, .6)"; ctx.lineCap = "round"; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(19, 56.5); ctx.lineTo(19, 90); ctx.stroke();
        ctx.beginPath(); ctx.ellipse(19, 91, 11, 1.8, 0, 0, Math.PI * 2); ctx.lineWidth = 1; ctx.stroke();

        SHARDS.forEach(function (points) {
            shape(ctx, points);
            ctx.fillStyle = "rgba(205, 218, 255, .35)"; ctx.fill();
            ctx.strokeStyle = "rgba(255, 255, 255, .8)"; ctx.lineWidth = .5; ctx.stroke();
        });
    }

    function bowlCenter(canvas) {
        var box = canvas.getBoundingClientRect();
        return { x: box.left + box.width / 2, y: box.top + (PAD + 26) * SCALE };
    }

    function shatter(x, y) {
        for (var i = 0; i < 46; i++) {
            var drop = i >= 22;
            debris.push({
                drop: drop, x: x + rnd(-14, 14), y: y + rnd(-28, 16), vx: rnd(-240, 130), vy: rnd(-300, 40),
                size: drop ? rnd(1, 2.6) : rnd(3, 9), angle: rnd(0, 7), spin: rnd(-14, 14), age: 0, life: rnd(.6, 1.2)
            });
        }
    }

    function drawBall(ctx, x, y, angle) {
        ctx.save();
        ctx.translate(x, y); ctx.rotate(angle);
        dot(ctx, 0, 0, 17, "#f4f2ff");
        ctx.save(); ctx.clip();
        ctx.fillStyle = "#e0245e";
        for (var i = 0; i < 3; i++) {
            ctx.rotate(Math.PI * 2 / 3);
            ctx.beginPath(); ctx.moveTo(0, 0); ctx.quadraticCurveTo(18, -12, 20, 4); ctx.quadraticCurveTo(10, 2, 0, 0); ctx.fill();
        }
        ctx.restore();
        ctx.strokeStyle = "#111440"; ctx.lineWidth = 1.2; ctx.beginPath(); ctx.arc(0, 0, 17, 0, Math.PI * 2); ctx.stroke();
        ctx.restore();
    }

    // Balle et éclats, sur le calque plein écran du premier plan.
    function drawBreaks(ctx, now, dt) {
        document.querySelectorAll(".nye-glass").forEach(function (canvas) {
            var g = canvas.nye;
            if (g.hit < 0) { return; }
            var t = now / 1000 - g.hit, to = bowlCenter(canvas);
            if (t < IMPACT) {
                var p = t / IMPACT;
                drawBall(ctx, to.x + (1 - p) * (innerWidth + 40 - to.x), to.y - Math.sin(p * Math.PI) * 70, -t * 22);
                return;
            }
            if (!g.smashed) { g.smashed = true; shatter(to.x, to.y); }
            // Après le choc, la balle rebondit et tombe hors de l'écran.
            var after = t - IMPACT;
            if (after < 1.2) { drawBall(ctx, to.x + 17 + 150 * after, to.y - 260 * after + 700 * after * after, after * 9); }
        });
        debris = debris.filter(function (d) {
            d.age += dt;
            d.vy += 700 * dt;
            d.x += d.vx * dt; d.y += d.vy * dt; d.angle += d.spin * dt;
            if (d.age >= d.life) { return false; }
            ctx.globalAlpha = 1 - d.age / d.life;
            if (d.drop) {
                dot(ctx, d.x, d.y, d.size, "#ffd666");
            } else {
                ctx.save(); ctx.translate(d.x, d.y); ctx.rotate(d.angle);
                shape(ctx, [[-d.size, -d.size * .4], [d.size, 0], [-d.size * .2, d.size]]);
                ctx.fillStyle = "rgba(210, 222, 255, .55)"; ctx.fill();
                ctx.strokeStyle = "#fff"; ctx.lineWidth = .8; ctx.stroke();
                ctx.restore();
            }
            ctx.globalAlpha = 1;
            return true;
        });
    }

    function smash(card) {
        var canvas = card && card.querySelector(".nye-glass");
        if (reduced || !canvas) { return; }
        canvas.nye.pour = -1;
        canvas.nye.smashed = false;
        canvas.nye.hit = performance.now() / 1000;
    }

    function newGlass() {
        var canvas = document.createElement("canvas");
        var dpr = window.devicePixelRatio || 1;
        canvas.className = "nye-glass";
        canvas.width = Math.round(W * SCALE * dpr);
        canvas.height = Math.round(H * SCALE * dpr);
        canvas.nye = {
            ctx: canvas.getContext("2d"), dpr: dpr, level: 0, target: 0, pour: -1, hit: -1, smashed: false, absent: false, last: 0,
            // Points de nucléation au fond (chacun son débit), bulles collées au verre, grains de mousse.
            trains: [-5.5, -2.5, 0, 2, 5].map(function (x) {
                return { x: x, clock: Math.random(), rate: rnd(.85, 1.2), count: Math.round(rnd(11, 16)) };
            }),
            free: many(14, function () { return { x: rnd(-9, 9), phase: Math.random(), rate: rnd(.6, .9) }; }),
            stuck: many(11, function (_, i) { return { side: i % 2 ? 1 : -1, y: rnd(8, 50), inset: rnd(.9, 3), r: rnd(.2, .55) }; }),
            foam: many(360, function () { return { x: Math.random(), y: Math.random(), r: rnd(.35, 1.15), phase: rnd(0, 7) }; })
        };
        return canvas;
    }

    // Part de la hauteur libre occupée par la mousse : elle jaillit, tient un instant, puis retombe.
    function froth(t) {
        if (t < 0) { return 0; }
        if (t < .25) { return 0; }
        if (t < .9) { return Math.sin((t - .25) / .65 * Math.PI / 2); }
        if (t < 1.5) { return 1; }
        return Math.max(0, Math.exp(-(t - 1.5) / 1.1) - .03) / .97;
    }

    function drawGlass(canvas, now) {
        var g = canvas.nye, ctx = g.ctx, time = reduced ? 0 : now / 1000;
        var dt = Math.min(.05, time - g.last || 0);
        g.last = time;
        g.level = reduced ? g.target : g.level + (g.target - g.level) * Math.min(1, dt * 2.2);
        var t = g.pour < 0 ? -1 : time - g.pour;
        if (t > POUR) { g.pour = t = -1; }
        var since = g.hit < 0 ? -1 : time - g.hit;
        if (since > 3) { g.hit = since = -1; }
        // Pendant les animations, elles l'emportent sur la Réponse affichée, encore en route.
        var broken = since >= 0 ? since >= IMPACT : g.absent && t < 0;
        var surface = 56 - g.level * 48;
        var foam = froth(t) * Math.max(0, surface - 2);
        var slosh = t < 0 ? .35 : .35 + 2.6 * Math.exp(-Math.max(0, t - .3) * 1.3);
        var wet = g.level > .005 || t >= 0;

        ctx.setTransform(g.dpr * SCALE, 0, 0, g.dpr * SCALE, 0, 0);
        ctx.clearRect(0, 0, W, H);
        ctx.translate(0, PAD);
        if (broken) {
            g.level = 0;
            drawBroken(ctx);
            return;
        }

        // Verre : voile très léger.
        ctx.fillStyle = "rgba(200, 212, 255, .10)";
        ctx.fill(BOWL);

        ctx.save();
        ctx.clip(BOWL);
        if (wet) {
            var wave = function (x) { return surface + Math.sin(x * .33 + time * 7) * slosh + Math.sin(x * .7 - time * 4.3) * slosh * .4; };
            var wine = ctx.createLinearGradient(0, surface, 0, 56);
            wine.addColorStop(0, "#ffe38a"); wine.addColorStop(.5, "#f7bd45"); wine.addColorStop(1, "#c9811c");
            ctx.beginPath(); ctx.moveTo(0, 60);
            for (var x = 0; x <= W; x += 1) { ctx.lineTo(x, wave(x)); }
            ctx.lineTo(W, 60); ctx.closePath();
            ctx.fillStyle = wine; ctx.fill();

            // Bulles de champagne : des chapelets fins partant de points fixes. Chaque bulle naît
            // minuscule, grossit et accélère en montant, donc les écarts s'allongent vers le haut.
            var depth = 55 - surface;
            var duration = 1.1 * Math.sqrt(Math.max(4, depth) / 48);
            var stir = t < 0 ? 1 : 1 + 1.2 * Math.exp(-t / 1.5);
            var bubble = function (x, p, size) {
                var y = 55 - depth * Math.pow(p, 1.6);
                if (y <= surface + slosh) { return; }
                // Le chapelet s'évase à peine, et seules les bulles les plus grosses zigzaguent.
                var bx = 19 + x * (.55 + .45 * p) + Math.sin(p * 22 + x) * p * p * .45;
                dot(ctx, bx, y, (.16 + .42 * p) * size, "rgba(255, 253, 232, .9)");
            };
            g.trains.forEach(function (train) {
                train.clock += dt * train.rate * stir / duration;
                // Moins de bulles par chapelet quand il y a peu de vin, pour éviter un trait continu.
                var n = Math.max(3, Math.round(train.count * Math.min(1, depth / 48)));
                for (var j = 0; j < n; j++) { bubble(train.x, (train.clock + j / n) % 1, 1); }
            });
            g.free.forEach(function (b) {
                b.phase = (b.phase + dt * b.rate * stir / duration) % 1;
                bubble(b.x, b.phase, .75);
            });

            // Cordon de fines bulles à la surface.
            g.foam.slice(0, 46).forEach(function (f) {
                var x = f.x * W;
                dot(ctx, x, wave(x) + f.y * 1.1 - .3, f.r * .45 * (.75 + .25 * Math.sin(time * 9 + f.phase)), "rgba(255, 251, 230, .95)");
            });
        }

        // Mousse : un amas de bulles qui pétillent, dont le haut s'affaisse en retombant.
        if (foam > .6) {
            var top = surface - foam;
            var body = ctx.createLinearGradient(0, top, 0, surface);
            body.addColorStop(0, "rgba(255, 252, 238, .75)"); body.addColorStop(1, "rgba(255, 225, 140, .9)");
            ctx.fillStyle = body; ctx.fillRect(0, top + 1.5, W, foam);
            g.foam.forEach(function (f) {
                var y = top + f.y * foam + Math.sin(time * 6 + f.phase) * .7;
                var pop = .65 + .35 * Math.sin(time * 9 + f.phase * 3);
                dot(ctx, f.x * W, y, f.r * pop, "rgba(255, 253, 244, .8)", "rgba(214, 160, 60, .55)");
            });
        }

        // Fines bulles accrochées à la paroi.
        g.stuck.forEach(function (b) {
            var edge = wall(b.y) + b.inset, x = b.side < 0 ? edge : W - edge;
            dot(ctx, x, b.y, b.r, "rgba(255, 255, 255, .18)", "rgba(255, 255, 255, .7)");
            dot(ctx, x - b.r * .35, b.y - b.r * .35, b.r * .3, "#fff");
        });
        ctx.restore();

        // Contour, buvant, reflets, jambe et pied.
        ctx.lineCap = "round";
        ctx.strokeStyle = "rgba(226, 232, 255, .6)"; ctx.lineWidth = .7; ctx.stroke(BOWL);
        ctx.beginPath(); ctx.ellipse(19, 1, 12, 1.1, 0, 0, Math.PI * 2); ctx.stroke();
        ctx.strokeStyle = "rgba(255, 255, 255, .45)"; ctx.lineWidth = 1.6;
        ctx.beginPath(); ctx.moveTo(9.5, 6); ctx.bezierCurveTo(7.5, 24, 9, 40, 14, 49); ctx.stroke();
        ctx.lineWidth = .8;
        ctx.beginPath(); ctx.moveTo(29, 8); ctx.lineTo(29.3, 20); ctx.stroke();
        ctx.strokeStyle = "rgba(226, 232, 255, .6)"; ctx.lineWidth = 2;
        ctx.beginPath(); ctx.moveTo(19, 56.5); ctx.lineTo(19, 90); ctx.stroke();
        ctx.beginPath(); ctx.ellipse(19, 91, 11, 1.8, 0, 0, Math.PI * 2); ctx.lineWidth = 1; ctx.stroke();

        // Jet : il descend du haut du canvas, ondule, puis se tarit par le haut.
        if (t >= 0 && t < 1.25) {
            var head = -PAD + (surface - foam + PAD) * Math.min(1, t / .25);
            var tail = -PAD + (surface - foam + PAD) * Math.max(0, (t - 1) / .25);
            ctx.strokeStyle = "rgba(255, 214, 102, .92)"; ctx.lineWidth = 2.6;
            ctx.beginPath(); ctx.moveTo(21, tail);
            for (var y = tail; y < head; y += 3) { ctx.lineTo(21 + Math.sin(y * .25 - time * 22) * .7, y); }
            ctx.stroke();
        }

        // Pétillement : des bulles éclatent et sautent au-dessus du verre tant que la mousse est haute.
        var fizz = froth(t);
        if (fizz > .15) {
            g.foam.slice(0, Math.round(28 * fizz)).forEach(function (f) {
                var p = (time * 2.6 + f.phase) % 1;
                dot(ctx, 9 + f.x * 20 + (f.y - .5) * 10 * p, surface - foam - p * 14, f.r * .38 * (1 - p), "rgba(255, 248, 215, .9)");
            });
        }
    }

    function fillFlute(card) {
        var counts = card.querySelectorAll(".summary-line > span, .breakdown .count");
        var canvas = card.querySelector(".nye-glass");
        card.toggleAttribute("data-nye-flute", counts.length === 3);
        if (counts.length !== 3) { if (canvas) { canvas.remove(); } return; }
        if (!canvas) { canvas = card.appendChild(newGlass()); }
        var mine = card.querySelector(".responded-row .present-text") ? 1 : 0;
        var others = Math.max(0, (parseInt(counts[0].textContent, 10) || 0) - mine);
        var coach = !!card.querySelector(".menu-trigger");
        canvas.nye.target = .5 * (coach || mine ? 1 : 0) + .5 * Math.min(1, others / FULL);
        canvas.nye.absent = !!card.querySelector(".responded-row .absent-text");
        if (reduced) { drawGlass(canvas, 0); }
    }

    function pour(card) {
        var canvas = card && card.querySelector(".nye-glass");
        if (reduced || !canvas) { return; }
        canvas.nye.hit = -1;
        canvas.nye.pour = performance.now() / 1000;
    }

    function refresh() {
        document.querySelectorAll(".header-divider").forEach(paintHero);
        document.querySelectorAll(".card-list > .card").forEach(fillFlute);
    }

    /* ---------- Feux d'artifice : en fond, au toucher de « Présent » et du ciel ---------- */
    var back, front, parts = [], last = 0, nextRocket = 0;
    var HUES = [45, 330, 195, 275, 18];

    function rnd(a, b) { return a + Math.random() * (b - a); }

    function celebrate(x, y) {
        if (reduced) { return; }
        parts.push({ rocket: true, layer: "front", x: x, y: y, vx: rnd(-30, 30), vy: -Math.max(320, y * 1.05), g: 260, drag: 0, life: 1.05, age: 0 });
    }

    /* Ciel tactile : un toucher hors des cartes et des commandes y envoie une fusée, plus grosse si l'on maintient. */
    var NOT_SKY = "a, button, input, select, textarea, label, form, .card, .tab-bar, .topline, .menu-backdrop";
    var hold = null, RISE = .6, GRAVITY = 260;

    function charge() { return Math.min(1, (performance.now() - hold.since) / 1200); }

    function onDown(e) {
        if (reduced || !e.isPrimary || e.button !== 0 || e.target.closest(NOT_SKY)) { return; }
        hold = { x: e.clientX, y: e.clientY, since: performance.now() };
    }

    function onUp(e) {
        // Un glissement n'est pas un toucher.
        if (hold && Math.hypot(e.clientX - hold.x, e.clientY - hold.y) < 12) {
            var rise = innerHeight - hold.y;
            parts.push({
                rocket: true, layer: "front", x: hold.x, y: innerHeight, vx: 0, vy: -rise / RISE - GRAVITY * RISE / 2,
                g: GRAVITY, drag: 0, life: RISE, age: 0, size: .8 + charge()
            });
        }
        hold = null;
    }

    // Le défilement tactile annule l'appui.
    function onCancel() { hold = null; }

    // L'appui long ne doit pas ouvrir le menu du navigateur.
    function onMenu(e) { if (hold) { e.preventDefault(); } }

    var SKY_EVENTS = { pointerdown: onDown, pointerup: onUp, pointercancel: onCancel, contextmenu: onMenu };

    function drawCharge(ctx) {
        if (!hold) { return; }
        ctx.strokeStyle = "#ffcf5c"; ctx.lineWidth = 3;
        ctx.beginPath(); ctx.arc(hold.x, hold.y, 10 + 30 * charge(), 0, Math.PI * 2); ctx.stroke();
    }

    function explode(x, y, layer, size) {
        var scale = size || (layer === "front" ? 1.15 : .85);
        var hue = HUES[Math.floor(Math.random() * HUES.length)], n = Math.round(54 * scale), ring = Math.random() < .3;
        for (var i = 0; i < n; i++) {
            var a = Math.PI * 2 * i / n, v = (ring ? 150 : rnd(40, 190)) * scale;
            parts.push({ layer: layer, x: x, y: y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, g: 70, drag: 1.5, life: rnd(.9, 1.7), age: 0, hue: hue + rnd(-12, 12) });
        }
    }

    function draw(ctx, p) {
        var k = 1 - p.age / p.life;
        ctx.globalAlpha = Math.max(0, Math.min(1, k * 1.6));
        ctx.strokeStyle = p.rocket ? "#ffe9a8" : "hsl(" + p.hue + " 100% " + (60 + 25 * k) + "%)";
        ctx.lineWidth = p.rocket ? 2.5 : 1.8;
        ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.lineTo(p.x - p.vx * .07, p.y - p.vy * .07); ctx.stroke();
        ctx.globalAlpha = 1;
    }

    function frame(now) {
        var dt = Math.min(.05, (now - last) / 1000 || 0), w = innerWidth, h = innerHeight;
        last = now;
        var layers = { back: back.getContext("2d"), front: front.getContext("2d") };
        layers.back.clearRect(0, 0, w, h);
        layers.front.clearRect(0, 0, w, h);
        if (now > nextRocket) {
            nextRocket = now + rnd(1300, 3200);
            parts.push({ rocket: true, layer: "back", x: rnd(w * .08, w * .92), y: h - 110, vx: rnd(-25, 25), vy: -rnd(h * .75, h * 1.02), g: h * .42, drag: 0, life: 1.4, age: 0 });
        }
        var alive = parts;
        parts = [];
        alive.forEach(function (p) {
            p.age += dt;
            p.vy += p.g * dt;
            var f = Math.max(0, 1 - p.drag * dt);
            p.vx *= f; p.vy *= f;
            p.x += p.vx * dt; p.y += p.vy * dt;
            if (p.rocket && (p.age >= p.life || p.vy > -40)) { explode(p.x, p.y, p.layer, p.size); return; }
            if (p.age < p.life) { draw(layers[p.layer], p); parts.push(p); }
        });
        document.querySelectorAll(".nye-glass").forEach(function (c) { drawGlass(c, now); });
        drawBreaks(layers.front, now, dt);
        drawCharge(layers.front);
        requestAnimationFrame(frame);
    }

    /* ---------- Démarrage et retrait ---------- */
    var running = false, observer = null, timer = 0, raf = 0;

    function onClick(e) {
        if (e.target.closest && e.target.closest(".nye-again")) {
            skipped++;
            document.querySelectorAll(".header-divider").forEach(paintHero);
        }
        var yes = e.target.closest && e.target.closest(".btn-present:not(:disabled)");
        if (yes) {
            var b = yes.getBoundingClientRect();
            celebrate(e.clientX || b.left + b.width / 2, e.clientY || b.top);
            pour(yes.closest(".card"));
        }
        var no = e.target.closest && e.target.closest(".btn-absent:not(:disabled)");
        if (no) { smash(no.closest(".card")); }
    }

    function resize() { [back, front].forEach(function (c) { c.width = innerWidth; c.height = innerHeight; }); }

    function layer(zIndex) {
        var c = document.createElement("canvas");
        c.style.cssText = "position:fixed;inset:0;pointer-events:none;z-index:" + zIndex;
        document.body.appendChild(c);
        return c;
    }

    function start() {
        back = layer(-1);
        front = layer(60);
        resize();
        addEventListener("resize", resize);
        document.addEventListener("click", onClick, true);
        Object.keys(SKY_EVENTS).forEach(function (name) { document.addEventListener(name, SKY_EVENTS[name]); });

        var pending = false;
        observer = new MutationObserver(function () {
            if (pending) { return; }
            pending = true;
            requestAnimationFrame(function () { pending = false; if (running) { refresh(); } });
        });
        observer.observe(document.getElementById("app"), { childList: true, subtree: true });
        timer = setInterval(refresh, 1000);
        refresh();
        if (!reduced) { raf = requestAnimationFrame(frame); }
    }

    function stop() {
        observer.disconnect();
        clearInterval(timer);
        cancelAnimationFrame(raf);
        removeEventListener("resize", resize);
        document.removeEventListener("click", onClick, true);
        Object.keys(SKY_EVENTS).forEach(function (name) { document.removeEventListener(name, SKY_EVENTS[name]); });
        hold = null;
        back.remove();
        front.remove();
        parts = [];
        debris = [];
        lastSeconds = 0;
        root.removeAttribute("data-nye-midnight");
        document.querySelectorAll(".header-divider").forEach(function (d) { d.innerHTML = ""; });
        document.querySelectorAll(".nye-glass").forEach(function (c) { c.remove(); });
        document.querySelectorAll("[data-nye-flute]").forEach(function (c) { c.removeAttribute("data-nye-flute"); });
    }

    function sync(active) {
        if (active === running) { return; }
        running = active;
        if (active) { start(); } else { stop(); }
    }

    // Au chargement, la page n'est pas encore lue : on attend #app.
    var wanted = false;
    window.setNouvelAn = function (active) {
        wanted = active;
        if (document.readyState !== "loading") { sync(active); }
    };
    document.addEventListener("DOMContentLoaded", function () { sync(wanted); });
})();
