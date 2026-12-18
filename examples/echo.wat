;; Echo the canonical request and add the capabilities before its closing brace.
(module
  (memory (export "memory") 1 1)
  (func (export "ub_v1") (param $length i32) (result i32)
    (local $prefix i32)
    (local.set $prefix (i32.sub (local.get $length) (i32.const 1)))
    (memory.copy (i32.const 32768) (i32.const 0) (local.get $prefix))
    (memory.init $suffix (i32.add (i32.const 32768) (local.get $prefix))
      (i32.const 0) (i32.const 43))
    (i32.add (local.get $prefix) (i32.const 43)))
  (data $suffix ",\"capabilities\":[\"observe\",\"play\",\"pause\"]}"))
