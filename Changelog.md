# Changelog

## [6.2.0](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v6.1.0...Vettvangur.DictionaryHelper-v6.2.0) (2026-12-11)


### Features

* add shorter Value and Format aliases ([b4f9378](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/b4f93789863797ecae69f6cab3b6773d84b96ef3))
* add shorter Value and Format aliases ([6edfa7c](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/6edfa7c375830c990b886e3dc0bb1a2cb78668be))

## [6.1.0](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v6.0.0...Vettvangur.DictionaryHelper-v6.1.0) (2026-12-11)


### Features

* support multi-culture defaults and tuple formatting arguments ([af57694](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/af57694ec0bd4451db00bfb9dd83e304428a86f4))
* support multi-culture defaults and tuple formatting arguments ([dea3555](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/dea355586eba0555381d08c0f3a41747e267b7a3))

## [6.0.0](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v6.0.0-rc...Vettvangur.DictionaryHelper-v6.0.0) (2026-11-30)


### Bug Fixes

* release stable version 6.0.0 ([8abab71](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/8abab713d906732ccd017158fcb7fea470ac86dd))
* release stable version 6.0.0 ([7ff3db6](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/7ff3db69f7bae27793943856d698144debd70c06))

## [6.0.0-rc](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v5.1.0-rc...Vettvangur.DictionaryHelper-v6.0.0-rc) (2026-11-30)


### ⚠ BREAKING CHANGES

* DictionaryCache fields are no longer public and DictionaryItem properties are init-only. Use the injected service for reads and object initializers for new items.

### Features

* add culture fallback and parameterized plural translations ([facb6e1](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/facb6e1a0349737c425cfc55d4ffd74af3627d05))
* add culture fallback and parameterized plural translations ([cb85efc](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/cb85efccf6dbe82720c4ac15d6214f88a0b6efad))


### Bug Fixes

* correct dictionary lookups and encapsulate cached items ([bad9aee](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/bad9aee08a39f8e18a06ab25dc2f5242f94efbef))

## [5.1.0-rc](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v5.0.3...Vettvangur.DictionaryHelper-v5.1.0-rc) (2026-11-30)


### Features

* support Umbraco 13, 17, 18 and 19 in one package ([e162bc0](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/e162bc01450553ce4c2f9baf931ac21025ee2a4b))
* support Umbraco 13, 17, 18 and 19 in one package ([cb35908](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/cb35908d8fe38d09094365c52ba6e5aae62ee1d0))

## [5.0.3](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v5.0.2...Vettvangur.DictionaryHelper-v5.0.3) (2026-11-26)


### Bug Fixes

* Keep texts up to date when editors change them ([7a365bf](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/7a365bf37f8a86854b7e7777a5ef8216df32d871))
* Tell other servers when a text is moved ([209db5e](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/209db5ef33486a6d412c24153c9b3d5c3713f5f7))


### Performance Improvements

* Faster dictionary lookups that stay up to date ([03f5ea2](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/03f5ea20836e85c42f6dcdb49a2b143415aa7f56))
* Make reading texts way faster ([e954db8](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/e954db8bce1616dc1df3bb630784324e408921d2))

## [5.0.2](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v5.0.1...Vettvangur.DictionaryHelper-v5.0.2) (2026-08-13)


### Bug Fixes

* **dictionary:** reuse existing final tree key ([8619d42](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/8619d424546937af91bdaa980fba38e4eb239349))
* **dictionary:** reuse existing final tree key ([ba86f51](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/ba86f51f40cf07e366e47ca8436763d039cd81db))

## [5.0.1](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/compare/Vettvangur.DictionaryHelper-v5.0.0...Vettvangur.DictionaryHelper-v5.0.1) (2026-08-12)


### Bug Fixes

* **dictionary:** correct culture and creation handling ([6a40cf6](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/6a40cf6a9e0852ef4c6316098453cbcbbbce39c6))
* **dictionary:** correct culture and creation handling ([fbed9ce](https://github.com/Vettvangur/Vettvangur.DictionaryHelper/commit/fbed9ce35f32b227bb97803333058c5435e7feec))
