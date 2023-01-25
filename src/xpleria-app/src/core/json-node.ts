/* eslint-disable @typescript-eslint/no-explicit-any */
import { JsonType } from './json-type';

export class JsonNode {
  key!: string;

  title!: string;
  description!: string;

  type!: JsonType;
  enum!: Array<any>;
  const: any;

  multipleOf!: number;
  maximum!: number;
  exclusiveMaximum!: number;
  minimum!: number;
  exclusiveMinimum!: number;

  maxLength!: number;
  minLength!: number;
  pattern!: string;

  items!: JsonNode | Array<JsonNode>;
  additionalItems!: JsonNode | Array<JsonNode>;
  maxItems!: number;
  minItems!: number;
  uniqueItems!: boolean;

  maxProperties!: number;
  minProperties!: number;
  required!: Array<string>;
  properties: any;
  patternProperties: any;
  additionalProperties!: JsonNode;
  dependencies: any;
  propertyNames!: JsonNode;

  allOf!: Array<JsonNode>;
  anyOf!: Array<JsonNode>;
  oneOf!: Array<JsonNode>;
  not!: JsonNode;

  default: any;
  readOnly!: boolean;
  writeOnly!: boolean;

  path!: string;
  value: any;
}
