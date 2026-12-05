## Examples

The company's style, in a new development pack:

    {"pack": "acme.style", "layer": "company", "settings": {"style.device_tag.page_prefix": true, "style.control_wire.cross_section_mm2": 0.75}}

One engineer's own habit:

    {"pack": "me.style", "layer": "personal", "settings": {"style.plc_point.variant": 0}}

## Workflow

1. Get the keys and current values with eplan_drawing_guide_get `{"topic": "style"}`. Set only keys the engineer has confirmed, usually from the profile-from-project comparison table.
2. Call this tool: it replaces the pack's style layer with exactly these settings and creates the pack when missing. Values are checked against the key's type, range and choices.
3. eplan_pack_build with the next version, then eplan_pack_enable for that version (the engineer approves it in EPLAN).
4. eplan_drawing_guide_get topic style again shows the values coming from the new plugin.
5. `personal` sets only style defaults: it never changes rule plugins, review checks or safety policies, and it ranks below cabinet, cabinet type and project values. A style plugin applies to every project once enabled, not only scratch ones. Disable it with eplan_pack_enable `enabled: false`.

## Fields

- `pack`, `layer`: the development pack and the layer written.
- `settings`: how many keys the layer sets.
- `created`: the pack was new. `changed`: false when the pack already had this style.
- `digest`: the development pack's digest.
- `hint`: the build and enable calls to make next.

## Errors

- INVALID_ARGUMENT: `pack` is not a pack id, `layer` is not company or personal, `settings` is not an object of 1 to 50 keys, or a key is not a style key (the message lists them). `metadata.violations` lists the problems.
- PACK_INVALID: a value does not fit its key (type, range or choices), or the development pack does not check clean. `metadata.problems` gives the places.
- TIMEOUT (retryable): another EplanMcp is changing the pack; call again in a moment.
