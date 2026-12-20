(() => {
  // Both the question and model output are untrusted text. Never insert them as HTML.
  const element = (tag, cls, value) => {
    const el = document.createElement(tag);
    el.className = cls;
    if (value) el.textContent = value;
    return el;
  };
  function parse(text) {
    const blocks = [];
    let group = '';
    for (const original of String(text).split(/\r?\n/)) {
      const line = original.trim().replace(/^(?:>\s*|#{1,6}\s*|[-*+•]\s+|\d+[.)]\s+)+/, '')
        .replace(/\*\*|__|~~|\x60/g, '').replace(/(^|\s)\*([^*]+)\*(?=\s|[.,;:]|$)/g, '$1$2')
        .replace(/\[([^\]]+)\]\([^)]+\)/g,'$1').trim();
      if (!line || /^[-=*_\s]+$/.test(line)) continue;
      if (line.length < 85 && (line.endsWith(':') || /^#{1,6}\s/.test(original.trim()) ||
          (/^\*\*[^*]+\*\*$/.test(original.trim()) && !line.includes(':')))) {
        group = line.replace(/:$/, '');
        continue;
      }
      const parts = line.match(/^(.{1,65}?)\s*:\s+(.+)$/);
      const title = parts ? parts[1] : group || 'Sugerencia';
      const detail = parts ? parts[2] : line;
      if (!parts && blocks.at(-1)?.title === title) blocks.at(-1).lines.push(detail);
      else blocks.push({title, lines:[detail]});
    }
    return blocks.length ? blocks : [{ title:'Respuesta', lines:[group || 'No se recibió una respuesta.'] }];
  }
  function theme(title) {
    const label = title.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
    if (/venc|fecha|plazo|caduc/.test(label)) return ['amber','time'];
    if (/falta.*previst/.test(label)) return ['coral','chart'];
    if (/agot|falta|urgente|riesgo|escasez|critico/.test(label)) return ['coral','basket'];
    if (/suficiente|alcanza|disponible|cubiert/.test(label)) return ['green','grid'];
    if (/rotacion|proyeccion|tendencia|ventas|demanda/.test(label)) return ['blue','chart'];
    if (/compra|repon|reposici|pedido|proveedor/.test(label)) return ['green','cart'];
    return ['purple','star'];
  }
  window.renderAdvice = (target, query, text, mode = 'ready', source = 'Gemini') => {
    const header = element('div','adviceHeading');
    const gem = element('span','gemIcon','✦');
    gem.setAttribute('aria-hidden','true');
    const titles = element('div','');
    titles.append(element('span','gemLabel',source),element('h2','',query));
    header.append(gem,titles);
    const content = element('div','adviceDeck');
    if (mode === 'ready') {
      for (const section of parse(text)) {
        const [category,icon] = theme(section.title);
        const clear = section.lines.length === 1 && /^(?:ningun[oa]s?|no hay alertas(?: reportadas)?|sin alertas)[.!]?$/i.test(section.lines[0]);
        const tone = clear ? 'green' : category;
        const card = element('article','adviceCard '+tone);
        const title = element('h3',''),badge = element('span','adviceGlyph');
        badge.innerHTML = ic(icon);
        title.append(badge,document.createTextNode(section.title));
        card.append(title);
        for (const line of section.lines) card.append(element('p','',line));
        content.append(card);
      }
    } else content.append(element('p','adviceMessage '+mode,text));
    target.replaceChildren(header,content);
  };
})();
