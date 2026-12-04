import { describe, expect, it } from 'vitest';
import { ArrayUtil } from '../../xpleria-utils/array.util';
import { Coordinates, GeoUtil } from '../../xpleria-utils/geo.util';
import { StringUtil } from '../../xpleria-utils/string.util';

describe('ArrayUtil.sort', () => {
  it('sorts by a nested property, case-insensitively for strings', () => {
    const items = [{ name: 'banana' }, { name: 'Apple' }, { name: 'cherry' }];

    ArrayUtil.sort(items, ['name']);

    expect(items.map((item) => item.name)).toEqual(['Apple', 'banana', 'cherry']);
  });

  it('sorts descending when asked', () => {
    const items = [{ n: 1 }, { n: 3 }, { n: 2 }];

    ArrayUtil.sort(items, ['n'], true);

    expect(items.map((item) => item.n)).toEqual([3, 2, 1]);
  });

  it('follows nested property paths', () => {
    const items = [{ a: { b: 2 } }, { a: { b: 1 } }];

    ArrayUtil.sort(items, ['a', 'b']);

    expect(items.map((item) => item.a.b)).toEqual([1, 2]);
  });
});

describe('GeoUtil', () => {
  it('addAngle wraps into the 0..360 range', () => {
    expect(GeoUtil.addAngle(350, 20)).toBe(10);
    expect(GeoUtil.addAngle(10, -20)).toBe(350);
  });

  it('angleIsCloser picks the nearer of two angles', () => {
    expect(GeoUtil.angleIsCloser(0, 10, 90)).toBe(true);
    expect(GeoUtil.angleIsCloser(0, 90, 10)).toBe(false);
  });

  it('angleIsInHemisphere checks the half-circle clockwise from the start angle', () => {
    expect(GeoUtil.angleIsInHemisphere(45, 0)).toBe(true);
    expect(GeoUtil.angleIsInHemisphere(270, 0)).toBe(false);
  });

  it('calculateAzimuth returns 90 degrees for a point due east', () => {
    const coordinates = [new Coordinates(0, 0), new Coordinates(0, 10)];

    expect(GeoUtil.calculateAzimuth(coordinates)).toBeCloseTo(90, 6);
  });
});

describe('StringUtil', () => {
  it('camelize converts hyphen, underscore and space separated words', () => {
    expect(StringUtil.camelize('my-long_name here')).toBe('myLongNameHere');
    expect(StringUtil.camelize('hello', true)).toBe('Hello');
  });

  it('decamelize splits camel case with the given separator', () => {
    expect(StringUtil.decamelize('myLongName', '_')).toBe('my_long_name');
  });
});
