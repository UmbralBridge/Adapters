;; Companion owns the HTTP transport. This module advertises only the explicit
;; operation appropriate for the current state, even with a broader grant.
(module
  (memory (export "memory") 2 2)
  (data (i32.const 65536) "\"state\":\"playing\"")
  (data (i32.const 65600) "\"state\":\"paused\"")
  (data (i32.const 65700) ",\"capabilities\":[\"observe\",\"pause\"]}")
  (data (i32.const 65800) ",\"capabilities\":[\"observe\",\"play\"]}")
  (data (i32.const 65900) ",\"capabilities\":[\"observe\"]}")
  ;; Canonical SDK JSON, bounded length. Session IDs cannot include quotes.
  (func $contains (param $n i32) (param $pattern i32) (param $size i32) (result i32)
    (local $i i32) (local $j i32)
    (loop $outer
      (if (i32.gt_u (i32.add (local.get $i) (local.get $size)) (local.get $n))
        (then (return (i32.const 0))))
      (local.set $j (i32.const 0))
      (loop $inner
        (if (i32.eq (local.get $j) (local.get $size)) (then (return (i32.const 1))))
        (if (i32.eq (i32.load8_u (i32.add (local.get $i) (local.get $j)))
                    (i32.load8_u (i32.add (local.get $pattern) (local.get $j))))
          (then (local.set $j (i32.add (local.get $j) (i32.const 1))) (br $inner))))
      (local.set $i (i32.add (local.get $i) (i32.const 1))) (br $outer))
    unreachable)
  (func (export "ub_v1") (param $n i32) (result i32)
    (local $start i32) (local $len i32)
    (local.set $start (i32.const 65900)) (local.set $len (i32.const 28))
    (if (call $contains (local.get $n) (i32.const 65536) (i32.const 17))
      (then (local.set $start (i32.const 65700)) (local.set $len (i32.const 36))))
    (if (call $contains (local.get $n) (i32.const 65600) (i32.const 16))
      (then (local.set $start (i32.const 65800)) (local.set $len (i32.const 35))))
    (local.set $n (i32.sub (local.get $n) (i32.const 1)))
    (memory.copy (i32.const 32768) (i32.const 0) (local.get $n))
    (memory.copy (i32.add (i32.const 32768) (local.get $n)) (local.get $start) (local.get $len))
    (i32.add (local.get $n) (local.get $len))))
